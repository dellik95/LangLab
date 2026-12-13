# Пошук за близькістю й фільтрація

SearchAsync порівнює вектор запиту з полем запису. Текстовий запит потребує налаштованого генератора. Для готового вектора звірте модель і розмірність. За кількох векторних полів виберіть VectorProperty явно.

```csharp
var options = new VectorSearchOptions<LessonRecord>
{
    Filter = x => x.Course == authorizedCourse,
    IncludeVectors = false
};
await foreach (var hit in lessons.SearchAsync(queryVector, top: 3, options: options))
    Console.WriteLine(hit.Record.Id);
```

Приклад використовує тип із [моделі запису](record-schema.md). Курс визначає сервер після авторизації. Для повної політики доступу також перевірте видимість і чинну ревізію. Перевірте, як конектор виконує фільтр щодо вибору кандидатів.

Покладіть найближчий фрагмент у закритий курс і другий за близькістю у відкритий. За top = 1 очікуйте відкритий фрагмент. Калібруйте поріг на відомих парах запитів, оскільки для відстані менше значення зазвичай краще, а для схожості більше.

## Microsoft Learn

- [vector-stores/how-to/build-vector-search-app](https://learn.microsoft.com/en-us/dotnet/ai/vector-stores/how-to/build-vector-search-app)
- [vector-stores/tutorial-vector-search](https://learn.microsoft.com/en-us/dotnet/ai/vector-stores/tutorial-vector-search)
- [vector-stores/vector-search](https://learn.microsoft.com/en-us/dotnet/ai/vector-stores/vector-search)
