# IChatClient і потокові відповіді

IChatClient у Microsoft.Extensions.AI приймає повідомлення з ролями й параметри генерації. Адаптер перетворює їх на запит конкретного провайдера. Через DI можна обгорнути клієнт телеметрією або кешуванням. Порядок обгорток визначає, чи побачить телеметрія звернення до кешу.

Для чату з репетитором передавайте історію в межах однієї сесії. GetResponseAsync повертає завершену відповідь. GetStreamingResponseAsync дає послідовність оновлень, серед яких можуть бути службові дані. Зберігайте їх окремо від тексту інтерфейсу.

```csharp
await foreach (var update in client.GetStreamingResponseAsync(
    messages, cancellationToken: ct))
{
    if (!string.IsNullOrEmpty(update.Text))
        await output.WriteAsync(update.Text.AsMemory(), ct);
}
```

У LangLab перевірте реалізацію IAiChatProvider перед додаванням потоку. Якщо порт повертає лише завершений результат, потрібен окремий контракт для оновлень. Перевірте локальну й хмарну моделі однаковим діалогом із двох реплік. Скасуйте другу відповідь посеред потоку та перевірте статус сесії.


## Microsoft Learn

- [overview](https://learn.microsoft.com/en-us/dotnet/ai/overview)
- [dotnet-ai-ecosystem](https://learn.microsoft.com/en-us/dotnet/ai/dotnet-ai-ecosystem)
- [microsoft-extensions-ai](https://learn.microsoft.com/en-us/dotnet/ai/microsoft-extensions-ai)
- [ichatclient](https://learn.microsoft.com/en-us/dotnet/ai/ichatclient)
- [quickstarts/prompt-model](https://learn.microsoft.com/en-us/dotnet/ai/quickstarts/prompt-model)
- [quickstarts/build-chat-app](https://learn.microsoft.com/en-us/dotnet/ai/quickstarts/build-chat-app)
- [quickstarts/chat-local-model](https://learn.microsoft.com/en-us/dotnet/ai/quickstarts/chat-local-model)
- [quickstarts/ai-templates](https://learn.microsoft.com/en-us/dotnet/ai/quickstarts/ai-templates)
- [get-started-app-chat-template](https://learn.microsoft.com/en-us/dotnet/ai/get-started-app-chat-template)
