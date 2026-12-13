# Виклик функцій і перевірка аргументів

AIFunctionFactory.Create формує опис функції зі сигнатури .NET. ChatOptions.Tools передає доступні операції моделі. Коли модель пропонує виклик, застосунок перевіряє аргументи, виконує функцію й повертає результат для наступної відповіді. UseFunctionInvocation автоматизує цей цикл. Не дублюйте його всередині агента, який уже виконує інструменти.

```csharp
var lookup = AIFunctionFactory.Create(
    (Guid lessonId) => reader.GetVisibleLessonAsync(currentUserId, lessonId, ct),
    name: "get_visible_lesson");
```

Це ескіз адаптера з умовним reader. Зі схеми модель отримує тільки lessonId. Ідентичність береться з поточного запиту. Обмежте час життя такого делегата запитом, щоб він не зберіг дані попереднього користувача.

Для некоректного GUID поверніть стислу підказку формату. Для чужого уроку припиніть виклик без розкриття вмісту. Перевірте, що повтор однакової помилки зупиняється та стек винятку не потрапляє в діалог.


## Microsoft Learn

- [quickstarts/use-function-calling](https://learn.microsoft.com/en-us/dotnet/ai/quickstarts/use-function-calling)
- [conceptual/calling-tools](https://learn.microsoft.com/en-us/dotnet/ai/conceptual/calling-tools)
- [how-to/access-data-in-functions](https://learn.microsoft.com/en-us/dotnet/ai/how-to/access-data-in-functions)
- [how-to/handle-invalid-tool-input](https://learn.microsoft.com/en-us/dotnet/ai/how-to/handle-invalid-tool-input)
