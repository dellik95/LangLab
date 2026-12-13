# Обробка документів і поділ на фрагменти

Microsoft.Extensions.DataIngestion розділяє читання документа, перетворення вмісту, поділ на фрагменти та запис. Зберігайте назву розділу й позицію в джерелі під час читання. Після втрати структури їх складно відновити для цитат. Автоматичні резюме й ключові слова зберігайте окремо від оригіналу.

KnowledgeRetrievalService у LangLab задає 650 символів на фрагмент і 100 символів перекриття. Для порівняння побудуйте другу версію, що спершу групує правило з прикладами, а потім ділить довгі блоки за токенами. Перекриття зберігає контекст на межі, але збільшує кількість повторів.

Перевірте урок, де заперечення стоїть наприкінці фрагмента, а приклад починається в наступному. Порівняйте частку відповідей із повним правилом, кількість дублікатів і витрати на індексацію. Повторний імпорт тієї самої ревізії має зберегти набір активних фрагментів.


## Microsoft Learn

- [conceptual/medi-library](https://learn.microsoft.com/en-us/dotnet/ai/conceptual/medi-library)
- [conceptual/data-ingestion](https://learn.microsoft.com/en-us/dotnet/ai/conceptual/data-ingestion)
- [quickstarts/process-data](https://learn.microsoft.com/en-us/dotnet/ai/quickstarts/process-data)
- [vector-stores/how-to/vector-store-data-ingestion](https://learn.microsoft.com/en-us/dotnet/ai/vector-stores/how-to/vector-store-data-ingestion)
