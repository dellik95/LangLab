# ADR-003: Взаємодія між модулями, Hangfire та SignalR

**Статус:** Прийнято  
**Пов’язані задачі:** `#9`, `#32`, `#40`, `#64`, `#88`, `#96`, `#117`

## Контекст

Модулі не можуть напряму звертатися до чужих `DbContext` або доменних сутностей (ADR-002). Потрібен чіткий стандарт, як модулі обмінюються даними синхронно, як гарантується доставка асинхронних подій, як працюють фонові завдання (Hangfire) і як дані доставляються в браузер у реальному часі (SignalR).

## Рішення: 3 канали взаємодії

### 1. Синхронна взаємодія (In-Process Contracts)
Використовується **лише** для швидких запитів читання або перевірки передумов, без яких поточна команда не може завершитися:
- Кожен модуль публікує вузький інтерфейс у `LangLab.<Module>.Contracts` (наприклад, `ILanguageRegistryReader`, `ILessonVisibilityQuery`, `IEntitlementChecker`).
- Інший модуль викликає цей інтерфейс через DI; реалізація живе в `Application`/`Infrastructure` модуля-власника та може кешувати результат у `HybridCache`.
- **Правило:** синхронний контракт **не змінює** стан іншого модуля в тій самій транзакції, якщо потрібна надійність (для побічних ефектів у чужому модулі використовується канал №2).

### 2. Асинхронна взаємодія (Transactional Outbox + Hangfire)
Використовується для всіх міжмодульних реакцій, зовнішніх викликів і довгих операцій:
1. У межах однієї БД-транзакції модуль-ініціатор зберігає зміни своєї сутності **та** запис у таблицю `OutboxMessage(Id, Type, PayloadJson, OccurredAtUtc, ProcessedAtUtc, RetryCount, Error)`.
2. Після коміту транзакції (або за коротким polling-розкладом) **Hangfire** ставить у чергу `OutboxDispatcherJob`, який десеріалізує подію та викликає всіх підписаних `IIntegrationEventHandler<TEvent>` в інших модулях.
3. Кожен обробник **ідемпотентний** (зберігає `ProcessedMessage(MessageId, HandlerName)` у своїй схемі), тому повторна доставка Hangfire безпечна.

#### Типові інтеграційні події
- `UserRegisteredIntegrationEvent` (`Identity`) → `SendActivationEmailJob` (Hangfire SMTP), ініціалізація дефолтних квот (`Ai`).
- `LessonCompletedIntegrationEvent` (`Learning`) → нарахування XP і серії за `targetLanguage`, перевірка досягнень, push у `SignalR`.
- `PracticeMistakeRecordedIntegrationEvent` (`Learning`) → оновлення черги «Робота над помилками» (`#123`).
- `SubscriptionChangedIntegrationEvent` (`Billing`) → оновлення `Entitlement` і AI-квот (`Ai`), інвалідація кешу.
- `UserDeletionRequestedIntegrationEvent` (`Identity`, `#96`) → кожен модуль (`Learning`, `Ai`, `Billing`) виконує свій `IDataRetentionHandler` у межах GDPR SLA ≤ 30 днів.

#### Черги Hangfire
- `critical` — листи активації/скидання пароля, webhook-обробка платежів.
- `default` — інтеграційні події, оновлення аналітики, генерація експорту даних.
- `low` — періодичне очищення GDPR (`#117`), масовий імпорт (`#20`/`#86`), TTS-прегенерація (`#119`), AI-eval (`#116`).

### 3. Realtime-комунікація (ASP.NET Core SignalR)
- **`/hubs/ai`** (авторизований JWT):
  - Стрімінг відповідей AI-викладача (`#40`) через `IAsyncEnumerable<AiStreamChunk>` (токен за токеном, підтримка `CancellationToken` при зупинці генерації).
  - У рольових діалогах (`#88`) окреме повідомлення `MissionGoalCompleted(goalId)` миттєво відмічає галочку місії в UI.
- **`/hubs/notifications`** (група `user:{userId}`):
  - Живе оновлення бейджа серії, отриманого XP, відкритого досягнення (`#32`, `#33`) та статусу готовності GDPR-експорту (`#96`).
- При масштабуванні на >1 інстанс API підключається **Redis Backplane** для SignalR.

## Діаграма послідовності (Завершення вправи → XP → Realtime UI)

```mermaid
sequenceDiagram
    participant SPA as Angular 22.3
    participant API as Learning Endpoint
    participant DB as SQL Server (learning)
    participant HF as Hangfire Worker
    participant Hub as SignalR (/hubs/notifications)

    SPA->>API: POST /api/practice/sessions/{id}/complete
    API->>DB: Save Session + OutboxMessage(SessionCompleted) [1 TX]
    API-->>SPA: 200 OK (SessionSummary)
    HF->>DB: Pick unprocessed OutboxMessage
    HF->>DB: Update UserLanguageXp + Check Achievements (idempotent)
    HF->>Hub: SendAsync("XpUpdated", { targetLanguage, deltaXp, streak })
    Hub-->>SPA: Live toast + streak badge update
```

## Антипатерни (заборонено)
- Прямі посилання між `Infrastructure`-проєктами різних модулів.
- Надсилання email або виклик зовнішнього LLM/Stripe напряму всередині відкритої БД-транзакції.
- Неідемпотентні Hangfire-джобі без перевірки повторного виконання.
