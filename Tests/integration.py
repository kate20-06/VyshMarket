import argparse
import concurrent.futures
import json
import os
import socket
import subprocess
import time
import urllib.error
import urllib.request
import urllib.parse
import uuid

BASE = os.environ.get("MARKET_URL", "http://localhost:8080")
NATS_PORT = int(os.environ.get("NATS_PORT", "4222"))


def uid():
    return str(uuid.uuid4())


def http(method, path, body=None, expected=200):
    data = None if body is None else urllib.parse.urlencode(body).encode()
    request = urllib.request.Request(BASE + path, data=data, method=method,
                                     headers={"Content-Type": "application/x-www-form-urlencoded"})
    try:
        with urllib.request.urlopen(request, timeout=10) as response:
            status, payload = response.status, response.read()
    except urllib.error.HTTPError as error:
        status, payload = error.code, error.read()
    assert status == expected, (method, path, status, payload)
    return json.loads(payload) if payload else None


def wait_for(check, seconds=60):
    deadline = time.monotonic() + seconds
    while time.monotonic() < deadline:
        try:
            result = check()
            if result:
                return result
        except (urllib.error.URLError, ConnectionError, AssertionError, OSError):
            pass
        time.sleep(0.5)
    raise AssertionError("Истекло время ожидания")


def account(user):
    http("POST", "/accounts", {"userId": user}, 201)


def deposit(user, amount):
    return http("POST", f"/accounts/{user}/deposit", {"amount": amount})


def balance(user):
    return http("GET", f"/accounts/{user}/balance")["balance"]


def order(user, amount):
    result = http("POST", "/orders",
                  {"userId": user, "amount": amount, "description": "Заказ"}, 201)
    assert result["status"] == "NEW"
    return result["id"]


def status(user, order_id):
    return http("GET", f"/orders/{order_id}?userId={user}")["status"]


def finished(user, order_id):
    return wait_for(lambda: (s if (s := status(user, order_id)) != "NEW" else None))


def publish_request(message):
    payload = json.dumps(message).encode()
    inbox = "_INBOX." + uid().replace("-", "")
    with socket.create_connection(("127.0.0.1", NATS_PORT), timeout=10) as sock:
        with sock.makefile("rb") as stream:
            assert stream.readline().startswith(b"INFO ")
            sock.sendall(b'CONNECT {"verbose":false,"pedantic":false}\r\n')
            sock.sendall(f"SUB {inbox} 1\r\n".encode())
            sock.sendall(f"PUB payment.requested {inbox} {len(payload)}\r\n".encode()
                         + payload + b"\r\n")
            while True:
                line = stream.readline()
                if line.startswith(b"PING"):
                    sock.sendall(b"PONG\r\n")
                elif line.startswith(b"MSG "):
                    length = int(line.split()[-1])
                    ack = json.loads(stream.read(length))
                    assert ack.get("stream") == "PAYMENT_REQUESTS" and not ack.get("error"), ack
                    return
                elif line.startswith(b"-ERR") or not line:
                    raise RuntimeError(line)


def sql(database, query):
    command = ["docker", "compose", "exec", "-T", "postgres", "psql",
               "-U", "market", "-d", database, "-At", "-c", query]
    return subprocess.check_output(command, text=True).strip()


def test_swagger():
    spec = http("GET", "/swagger/v1/swagger.json")
    operations = [op for path in spec["paths"].values() for op in path.values()]
    assert len(operations) == 6
    assert {tag["name"] for tag in spec["tags"]} == {"Счета", "Заказы"}
    assert all(any("А" <= c <= "я" for c in op["summary"])
               and op.get("description") for op in operations)
    for path in ("/accounts", "/accounts/{userId}/deposit", "/orders"):
        form = spec["paths"][path]["post"]["requestBody"]["content"]["application/x-www-form-urlencoded"]["schema"]
        assert form["properties"] and all(field.get("description") and "example" in field
                                          for field in form["properties"].values())
    print("Swagger: 6 методов, две группы, формы и русские описания")


def test_basic():
    user = uid()
    account(user)
    assert balance(user) == 0
    http("POST", "/accounts", {"userId": user}, 409)
    http("POST", f"/accounts/{user}/deposit", {"amount": -1}, 400)
    http("GET", f"/accounts/{uid()}/balance", expected=404)
    http("POST", f"/accounts/{uid()}/deposit", {"amount": 1}, 404)
    assert deposit(user, 1000)["balance"] == 1000
    good = order(user, 300)
    assert finished(user, good) == "FINISHED"
    assert balance(user) == 700
    bad = order(user, 800)
    assert finished(user, bad) == "CANCELLED"
    assert balance(user) == 700
    no_account = uid()
    missing = order(no_account, 100)
    assert finished(no_account, missing) == "CANCELLED"
    assert {item["id"] for item in http("GET", f"/orders?userId={user}")} == {good, bad}
    http("GET", f"/orders/{good}?userId={no_account}", expected=404)
    http("POST", "/orders", {"userId": user, "amount": 0, "description": "Заказ"}, 400)
    print("Счета, заказы, оплата, нехватка средств, отсутствие счёта")


def test_duplicates(check_db):
    user = uid()
    account(user)
    deposit(user, 1000)
    order_id = order(user, 300)
    assert finished(user, order_id) == "FINISHED"
    message = {"messageId": uid(), "orderId": order_id, "userId": user, "amount": 300}
    if check_db:
        original = json.loads(sql("orders_db",
            f"SELECT payload::text FROM outbox WHERE payload->>'orderId' = '{order_id}'"))
        publish_request(original)
    publish_request(message)
    publish_request(message)
    other = dict(message, messageId=uid())
    publish_request(other)
    if check_db:
        wait_for(lambda: sql("payments_db",
            f"SELECT count(*) FROM inbox WHERE message_id IN ('{message['messageId']}', '{other['messageId']}')") == "2")
        assert sql("payments_db", f"SELECT count(*) FROM payments WHERE order_id = '{order_id}'") == "1"
    marker = order(user, 100)
    assert finished(user, marker) == "FINISHED"
    assert balance(user) == 600
    print("Дубликаты входящего сообщения и повторный запрос оплаты одного заказа")


def test_concurrency():
    user = uid()
    account(user)
    deposit(user, 1000)
    with concurrent.futures.ThreadPoolExecutor(max_workers=10) as pool:
        ids = list(pool.map(lambda value: order(user, value), [800, 700]))
        results = list(pool.map(lambda order_id: finished(user, order_id), ids))
    assert sorted(results) == ["CANCELLED", "FINISHED"]
    assert balance(user) in (200, 300)
    initial = balance(user)
    with concurrent.futures.ThreadPoolExecutor(max_workers=10) as pool:
        list(pool.map(lambda _: deposit(user, 10), range(30)))
    assert balance(user) == initial + 300
    initial = balance(user)
    with concurrent.futures.ThreadPoolExecutor(max_workers=10) as pool:
        deposits = [pool.submit(deposit, user, 10) for _ in range(20)]
        orders = [pool.submit(order, user, 50) for _ in range(4)]
        for future in deposits:
            future.result()
        mixed = [future.result() for future in orders]
    assert all(finished(user, order_id) == "FINISHED" for order_id in mixed)
    assert balance(user) == initial
    print("Конкурентные заказы и пополнения")


def test_outage():
    user = uid()
    account(user)
    deposit(user, 1000)
    subprocess.run(["docker", "compose", "stop", "nats"], check=True)
    try:
        order_id = order(user, 100)
        assert status(user, order_id) == "NEW"
        assert balance(user) == 1000
        assert sql("orders_db", f"SELECT count(*) FROM outbox WHERE payload->>'orderId' = '{order_id}' AND published_at IS NULL") == "1"
        subprocess.run(["docker", "compose", "restart", "orders"], check=True)
    finally:
        subprocess.run(["docker", "compose", "start", "nats"], check=True)
    assert finished(user, order_id) == "FINISHED"
    assert balance(user) == 900
    print("Восстановление Outbox после сбоя брокера и перезапуска Orders")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--local", action="store_true", help="Не обращаться к Docker")
    parser.add_argument("--outage", action="store_true", help="Проверить перезапуск NATS и Orders")
    args = parser.parse_args()
    wait_for(lambda: http("GET", "/swagger/v1/swagger.json"))
    test_swagger()
    test_basic()
    test_duplicates(not args.local)
    test_concurrency()
    if args.outage:
        test_outage()
    print("Все выбранные проверки пройдены")
