# Колекції, запис і міграції

GetCollection повертає об’єкт доступу до колекції. EnsureCollectionExistsAsync створює відсутню колекцію. Для наявної схеми окремо порівняйте ключі, розмірність, індекси та метрику з вимогами моделі.

```csharp
var lessons = store.GetCollection<string, LessonRecord>("lessons_v2");
await lessons.EnsureCollectionExistsAsync();
await lessons.UpsertAsync(record);
var saved = await lessons.GetAsync(record.Id);
```

Для повторюваного імпорту формуйте ключ із джерела, ревізії й номера фрагмента. Запишіть оновлений текст з тим самим ключем і прочитайте його повторно. Перевірте поведінку пропущених полів під час заміни. На тестовій колекції виконайте DeleteAsync та перевірте відсутність запису.

При зміні розмірності заповніть нову колекцію з першоджерела. Порівняйте множини ключів і результати контрольних запитів. Перемкніть генератор і колекцію разом. Збережіть попередню пару для відкату.


## Microsoft Learn

- [vector-stores/how-to/use-vector-stores](https://learn.microsoft.com/en-us/dotnet/ai/vector-stores/how-to/use-vector-stores)
- [vector-stores/manage-data](https://learn.microsoft.com/en-us/dotnet/ai/vector-stores/manage-data)
