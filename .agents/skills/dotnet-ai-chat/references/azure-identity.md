# Автентифікація Azure та вибір розгортання

Клієнт Azure використовує адресу ресурсу, облікові дані та ім’я розгортання моделі. DefaultAzureCredential із Azure.Identity перебирає джерела облікових даних. Локально це може бути профіль розробника, а в App Service — керована ідентичність застосунку.

Для App Service увімкніть ідентичність, призначте роль для виклику моделі на потрібному ресурсі та зафіксуйте вибрану ідентичність у конфігурації. Для кількох користувацьких ідентичностей явно задайте client ID. Перевірте, який саме обліковий запис спрацював у середовищі розгортання.

Якщо локальний запит працює, а серверний повертає 403, звірте область призначення ролі та мережеві обмеження. Для 404 перевірте endpoint, маршрут API й ім’я deployment. У діагностиці LangLab залиште ідентифікатор запиту та код відповіді без токена.


## Microsoft Learn

- [azure-ai-services-authentication](https://learn.microsoft.com/en-us/dotnet/ai/azure-ai-services-authentication)
- [how-to/app-service-aoai-auth](https://learn.microsoft.com/en-us/dotnet/ai/how-to/app-service-aoai-auth)
- [resources/azure-ai](https://learn.microsoft.com/en-us/dotnet/ai/resources/azure-ai)
