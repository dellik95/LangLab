# Ембединги й сумісність моделей

IEmbeddingGenerator<string, Embedding<float>> відображає текст у числовий вектор. Відносна близькість векторів дає сигнал про зміст текстів. Для багатомовного пошуку перевірте, чи модель зближує українське запитання з відповідним іспанським поясненням.

```csharp
var batch = await generator.GenerateAsync(texts, cancellationToken: ct);
if (batch.Count != texts.Length)
    throw new InvalidOperationException("Incomplete embedding batch");
```

У цьому прикладі texts є масивом рядків. Перед записом звірте відповідність позицій, довжину кожного Vector і скінченність компонентів. До ключа кешу додайте версію моделі, режим документа або запиту, нормалізацію та хеш тексту.

Навіть однакова довжина двох векторів не гарантує сумісності координат. Для переходу на іншу модель переобчисліть корпус і перевірте пари «минулий час» та «pretérito» поряд із близьким за словами, але нерелевантним уроком.


## Microsoft Learn

- [iembeddinggenerator](https://learn.microsoft.com/en-us/dotnet/ai/iembeddinggenerator)
- [conceptual/embeddings](https://learn.microsoft.com/en-us/dotnet/ai/conceptual/embeddings)
