# Модель запису Microsoft.Extensions.VectorData

VectorStore представляє сховище, а VectorStoreCollection<TKey,TRecord> пов’язує колекцію з типами ключа та запису. Конектор перетворює опис полів на схему конкретної бази. Для стабільної схеми зручно мати окремий DTO з атрибутами. Для конфігурованих полів використовуйте VectorStoreCollectionDefinition.

```csharp
using Microsoft.Extensions.VectorData;

public sealed class LessonRecord
{
    [VectorStoreKey] public required string Id { get; set; }
    [VectorStoreData(IsIndexed = true)] public required string Course { get; set; }
    [VectorStoreData] public required string Text { get; set; }
    [VectorStoreVector(1536)] public ReadOnlyMemory<float> Vector { get; set; }
}
```

1536 тут лише приклад. Звірте довжину з реальною відповіддю генератора. Ключ ідентифікує фрагмент, Course бере участь у фільтрі, Text дає матеріал для цитування. Для LangLab додайте ревізію, видимість і мову відповідно до можливостей конектора. Зіставте схему з KnowledgeChunk та перевірте фізичні назви полів у базі.


## Microsoft Learn

- [conceptual/mevd-library](https://learn.microsoft.com/en-us/dotnet/ai/conceptual/mevd-library)
- [vector-stores/overview](https://learn.microsoft.com/en-us/dotnet/ai/vector-stores/overview)
- [vector-stores/define-your-data-model](https://learn.microsoft.com/en-us/dotnet/ai/vector-stores/define-your-data-model)
