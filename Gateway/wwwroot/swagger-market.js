(() => {
    const labels = {
        "Execute": "Выполнить",
        "Try it out": "Заполнить",
        "Cancel": "Отмена",
        "Clear": "Очистить",
        "Parameters": "Параметры",
        "No parameters": "Нет параметров адресной строки",
        "Request body": "Данные запроса",
        "Responses": "Ответы",
        "Server response": "Ответ сервера",
        "Response body": "Тело ответа",
        "Response headers": "Заголовки ответа",
        "Request URL": "Адрес запроса"
    };

    function userId() {
        return document.cookie.split("; ").find(item => item.startsWith("market-user="))?.split("=")[1];
    }

    function addTools() {
        const info = document.querySelector(".swagger-ui .information-container .info");
        const id = userId();
        if (!info || !id || info.querySelector(".market-tools")) return;
        const panel = document.createElement("section");
        panel.className = "market-tools";
        panel.innerHTML = '<strong>Идентификатор тестового пользователя</strong><div class="market-row"><input aria-label="Идентификатор тестового пользователя" readonly><button type="button" class="market-copy">Копировать ID</button><button type="button" class="market-new">Новый пользователь</button></div><p class="market-hint">Этот ID подставлен в примеры запросов. Новый пользователь получает новый ID; существующие счета и заказы не удаляются.</p>';
        const input = panel.querySelector("input");
        input.value = id;
        panel.querySelector(".market-copy").addEventListener("click", async event => {
            try {
                await navigator.clipboard.writeText(input.value);
                event.target.textContent = "Скопировано";
            } catch {
                input.select();
            }
        });
        panel.querySelector(".market-new").addEventListener("click", () => {
            document.cookie = "market-user=; Max-Age=0; Path=/; SameSite=Lax";
            location.reload();
        });
        info.append(panel);
    }

    function translate() {
        addTools();
        document.querySelectorAll(".swagger-ui button, .swagger-ui h4, .swagger-ui h5, .swagger-ui label, .swagger-ui .opblock-description-wrapper p").forEach(element => {
            if (element.childElementCount === 0 && labels[element.textContent.trim()])
                element.textContent = labels[element.textContent.trim()];
        });
    }

    new MutationObserver(translate).observe(document.documentElement, { childList: true, subtree: true });
    translate();
})();
