using System.Text.Json.Nodes;

public sealed class SwaggerDocument(HttpClient client, IConfiguration configuration)
{
    public async Task<JsonObject> GetAsync(Guid demoUser, CancellationToken ct)
    {
        var documents = await Task.WhenAll(ReadAsync("payments", ct), ReadAsync("orders", ct));
        var paths = new JsonObject();
        var schemas = new JsonObject();
        foreach (var document in documents)
        {
            foreach (var (name, schema) in document["components"]?["schemas"]?.AsObject() ?? new JsonObject())
            {
                if (!schemas.ContainsKey(name))
                    schemas.Add(name, schema!.DeepClone());
                else if (!JsonNode.DeepEquals(schemas[name], schema))
                    throw new InvalidOperationException($"Конфликт схемы {name}.");
            }
            foreach (var (path, operations) in document["paths"]!.AsObject())
                paths.Add(path, operations!.DeepClone());
        }

        var orderedPaths = new JsonObject();
        foreach (var path in new[] { "/accounts", "/accounts/{userId}/deposit", "/accounts/{userId}/balance", "/orders", "/orders/{orderId}" })
        {
            var operations = paths[path]!.DeepClone().AsObject();
            foreach (var (method, operation) in operations)
                Describe(path, method, operation!.AsObject(), demoUser);
            orderedPaths.Add(path, operations);
        }

        return new JsonObject
        {
            ["openapi"] = "3.0.1",
            ["info"] = new JsonObject
            {
                ["title"] = "ВышМаркет",
                ["version"] = "v1",
                ["description"] = """
                    Создайте счёт, пополните баланс, оформите заказ и проверьте его статус.
                    
                    1. В группе «Счета» создайте счёт и пополните его, например на 1000 ₽.
                    2. В группе «Заказы» оформите заказ, например на 300 ₽.
                    3. Скопируйте идентификатор id из ответа и проверьте статус заказа. После оплаты статус изменится с NEW на FINISHED или CANCELLED.
                    4. Проверьте оставшийся баланс.
                    
                    Во всех методах используйте один и тот же идентификатор пользователя. Поля уже содержат примеры; их можно изменить. Нажмите «Выполнить», чтобы отправить запрос.
                    """
            },
            ["servers"] = new JsonArray(new JsonObject { ["url"] = "/" }),
            ["tags"] = new JsonArray(new JsonObject { ["name"] = "Счета", ["description"] = "Создание счёта, пополнение и проверка баланса." },
                new JsonObject { ["name"] = "Заказы", ["description"] = "Оформление заказа и просмотр результата оплаты." }),
            ["paths"] = orderedPaths,
            ["components"] = new JsonObject { ["schemas"] = schemas }
        };
    }

    private async Task<JsonObject> ReadAsync(string service, CancellationToken ct)
    {
        var address = configuration[$"ReverseProxy:Clusters:{service}:Destinations:{service}:Address"]
            ?? throw new InvalidOperationException($"Не указан адрес {service}.");
        using var response = await client.GetAsync(new Uri(new Uri(address), "/swagger/v1/swagger.json"), ct);
        response.EnsureSuccessStatusCode();
        return JsonNode.Parse(await response.Content.ReadAsStringAsync(ct))!.AsObject();
    }

    private static void Describe(string path, string method, JsonObject operation, Guid demoUser)
    {
        operation["tags"] = new JsonArray(path.StartsWith("/accounts") ? "Счета" : "Заказы");
        operation["description"] = (path, method) switch
        {
            ("/accounts", "post") => "Введите идентификатор пользователя и выполните запрос. Будет создан счёт с нулевым балансом. Для уже существующего счёта вернётся 409.",
            ("/accounts/{userId}/deposit", "post") => "Введите идентификатор созданного счёта и сумму пополнения в рублях. Ответ содержит новый баланс.",
            ("/accounts/{userId}/balance", "get") => "Введите идентификатор пользователя, чтобы увидеть его текущий баланс.",
            ("/orders", "post") => "Введите идентификатор пользователя, стоимость и описание покупки. Заказ создаётся со статусом NEW, оплата выполняется асинхронно. В ответе поле id содержит идентификатор заказа.",
            ("/orders", "get") => "Введите идентификатор пользователя. В ответе будут все его заказы с идентификаторами, суммами и статусами.",
            _ => "Введите идентификатор пользователя и id заказа из ответа создания или списка заказов. NEW — ожидает оплаты, FINISHED — оплачен, CANCELLED — оплата не прошла."
        };

        if (operation["parameters"] is JsonArray parameters)
        {
            foreach (var item in parameters)
            {
                var parameter = item!.AsObject();
                var name = parameter["name"]!.GetValue<string>();
                parameter["description"] = name == "userId" ? "Идентификатор пользователя (UUID). Используйте тот же, что при создании счёта."
                    : "Идентификатор заказа (UUID). Скопируйте поле id из ответа создания заказа или списка заказов.";
                parameter["required"] = true;
                if (name == "userId") parameter["example"] = demoUser.ToString();
            }
        }

        if (operation["requestBody"]?["content"]?["application/x-www-form-urlencoded"]?["schema"] is JsonObject form)
        {
            operation["requestBody"]!["required"] = true;
            var properties = form["properties"]!.AsObject();
            var required = new JsonArray();
            foreach (var (name, prop) in properties)
            {
                var property = prop!.AsObject();
                required.Add(name);
                switch (name.ToLowerInvariant())
                {
                    case "userid":
                        property["title"] = "Идентификатор пользователя";
                        property["description"] = "**Идентификатор пользователя.** Один и тот же UUID используется при создании счёта и заказов.";
                        property["example"] = demoUser.ToString();
                        break;
                    case "amount":
                        property["title"] = path == "/orders" ? "Стоимость заказа, ₽" : "Сумма пополнения, ₽";
                        property["description"] = (path == "/orders" ? "**Стоимость заказа.**" : "**Сумма пополнения.**") + " Положительная сумма в рублях, не более двух знаков после запятой.";
                        property["example"] = path == "/orders" ? 300 : 1000;
                        property["minimum"] = 0.01;
                        property["maximum"] = 999999999999.99m;
                        property["multipleOf"] = 0.01;
                        break;
                    case "description":
                        property["title"] = "Описание заказа";
                        property["description"] = "**Описание заказа.** Название или описание покупки (до 1000 символов).";
                        property["example"] = "Книга";
                        property["minLength"] = 1;
                        property["maxLength"] = 1000;
                        break;
                }
            }
            form["required"] = required;
        }

        if (operation["responses"] is JsonObject responses)
        {
            foreach (var (status, response) in responses)
                response!["description"] = status switch
                {
                    "200" => "Запрос выполнен",
                    "201" => path == "/orders" ? "Заказ создан, оплата ожидается" : "Счёт создан",
                    "400" => "Некорректные данные",
                    "404" => "Счёт или заказ не найден",
                    "409" => "Счёт пользователя уже существует",
                    _ => "Ответ сервера"
                };
        }
    }
}
