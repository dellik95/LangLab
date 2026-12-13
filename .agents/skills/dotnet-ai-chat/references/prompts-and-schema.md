# Промпти, токени та структурована відповідь

Модель генерує послідовність токенів. Їхня кількість залежить від токенізатора, мови й пунктуації. Для вікна у 8192 токени з резервом 1024 на відповідь і 512 на інструкції залишається 6656 на історію, схеми інструментів і джерела. Рахуйте весь запит відповідним токенізатором.

Почніть із завдання без прикладів. Якщо модель плутає ser та estar, додайте два контрастні речення з очікуваними відповідями. Для складної вправи розділіть генерацію й перевірку на окремі кроки. Просіть коротке пояснення граматичного правила, яке можна перевірити.

```csharp
record Exercise(string[] Choices, int AnswerIndex);
```

За підтримки структурованого виводу передайте тип через GetResponseAsync<Exercise>. Після успішного розбору перевірте непорожні унікальні варіанти та умову 0 <= AnswerIndex < Choices.Length. Для двох варіантів індекс 2 порушує контракт вправи, навіть якщо JSON відповідає схемі. Обробіть відмову моделі окремо від помилки розбору.


## Microsoft Learn

- [quickstarts/structured-output](https://learn.microsoft.com/en-us/dotnet/ai/quickstarts/structured-output)
- [conceptual/how-genai-and-llms-work](https://learn.microsoft.com/en-us/dotnet/ai/conceptual/how-genai-and-llms-work)
- [conceptual/understanding-tokens](https://learn.microsoft.com/en-us/dotnet/ai/conceptual/understanding-tokens)
- [conceptual/prompt-engineering-dotnet](https://learn.microsoft.com/en-us/dotnet/ai/conceptual/prompt-engineering-dotnet)
- [conceptual/chain-of-thought-prompting](https://learn.microsoft.com/en-us/dotnet/ai/conceptual/chain-of-thought-prompting)
- [conceptual/zero-shot-learning](https://learn.microsoft.com/en-us/dotnet/ai/conceptual/zero-shot-learning)
- [how-to/use-tokenizers](https://learn.microsoft.com/en-us/dotnet/ai/how-to/use-tokenizers)
