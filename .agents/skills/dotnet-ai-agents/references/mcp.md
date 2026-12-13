# Протокол MCP, клієнт і сервер

Model Context Protocol відокремлює реалізацію інструментів на сервері від клієнта, який надає їх моделі. Під час ініціалізації сторони узгоджують можливості. Клієнт запитує список інструментів, відбирає дозволені схеми й передає конкретні виклики серверу. Ресурси читаються окремо від викликів функцій.

Для локального сервера через stdio залишайте стандартний вивід для протоколу й пишіть журнали в stderr. Для віддаленого сервера перевіряйте адресу, автентифікацію та права кожного виклику. Не передавайте токен у параметрах, які формує модель.

Приклад для LangLab — сервер із доступом лише до читання опублікованих правил. Додайте до тестового сервера інструмент видалення й перевірте, що клієнт його відкидає. Перед публікацією звірте server.json з назвою, версією та способом запуску пакета. Запис у реєстрі описує спосіб підключення і сам по собі не надає доступу.


## Microsoft Learn

- [get-started-mcp](https://learn.microsoft.com/en-us/dotnet/ai/get-started-mcp)
- [quickstarts/build-mcp-client](https://learn.microsoft.com/en-us/dotnet/ai/quickstarts/build-mcp-client)
- [quickstarts/build-mcp-server](https://learn.microsoft.com/en-us/dotnet/ai/quickstarts/build-mcp-server)
- [quickstarts/publish-mcp-registry](https://learn.microsoft.com/en-us/dotnet/ai/quickstarts/publish-mcp-registry)
- [resources/mcp-servers](https://learn.microsoft.com/en-us/dotnet/ai/resources/mcp-servers)
