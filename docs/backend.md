# Технічний довідник бекенду (.NET 11 / C# 15)

**Мова / Language:** **Українська** | [English](en/backend.md)

Бекенд **LangLab** реалізовано на **.NET 11 (C# 15)** як модульний моноліт у рішенні [`src/backend/LangLab.slnx`](../src/backend/LangLab.slnx) (28 проєктів: `BuildingBlocks`, 4 доменні модулі, `LangLab.Api`, 2 CLI-інструменти та 6 тестових проєктів).

---

## 1. Організація проєктів і модулів

```text
src/backend/
├── BuildingBlocks/
│   ├── LangLab.BuildingBlocks.Domain          # Entity<TId>, Outcome<T>, DomainFailure, LanguageCode, SharedHelpers
│   ├── LangLab.BuildingBlocks.Application     # IClock, ICurrentUser, IEntitlementChecker, IDataRetentionHandler, Policies
│   └── LangLab.BuildingBlocks.Infrastructure  # EF Interceptors, LangLabDbContextExtensions, Outbox, HybridCache, Clock
├── Modules/
│   ├── Identity/   (Contracts, Domain, Application, Infrastructure, Tests)  # schema: identity
│   ├── Content/    (Contracts, Domain, Application, Infrastructure, Tests)  # schema: content
│   ├── Ai/         (Contracts, Domain, Application, Infrastructure, Tests)  # schema: ai
│   └── Billing/    (Contracts, Domain, Application, Infrastructure, Tests)  # schema: billing
├── LangLab.Api/                               # Composition Root, Minimal APIs (36 груп), SignalR, Middleware, Speech, Analytics
├── LangLab.Api.Tests/                         # Інтеграційні, контрактні та TTS-кеш тести
└── tools/
    ├── LangLab.Migrator/                      # Ідемпотентний раннер EF Core міграцій + початковий seed
    └── ContentImporter/                       # CLI-імпортер курсів/модулів/уроків/вправ/лексем із JSON
tests/architecture/LangLab.ArchitectureTests/  # NetArchTest-правила чистоти шарів та 4-модульної ізоляції
```

---

## 2. Чотири доменні модулі та їх відповідальність

| Модуль | SQL-схема / DbContext | Ключові сутності | Міжмодульні контракти (`*.Contracts`) |
|---|---|---|---|
| **Identity** | `identity` / `IdentityDbContext` | `User`, `UserProfile`, `UserLanguageProfile`, `Role`, `RoleAssignment`, `RefreshSession`, `SecurityToken`, `ExternalLogin`, `MfaCredential`, `MfaRecoveryCode`, `MfaLoginChallenge`, `OidcAuthState`, `UserConsent`, `DataRequest`, `AuditEntry`, `ReminderPreference`, `ReminderDelivery`, `PushSubscription`, `SystemSetting`, `FeatureFlag`, `SystemJobRun`, `OutboxMessage` | `IUserLearningContextReader`, `IUserBillingPlanSync`, `AuthorizationPolicies`, `IdentityRoles` |
| **Content** | `content` / `ContentDbContext` | `Language`, `Course` (вкл. `Program`), `Module`, `Lesson` (`ContentJson` v2 + `IsDemoPreview`), `Exercise`, `ExerciseSession`, `ExerciseAttempt`, `UserMistake`, `CourseEnrollment`, `LessonProgress`, `LearningActivity`, `UserStreak`, `Achievement`, `Lexeme`, `UserWord`, `WordReviewState` (FSRS-5), `GrammarTopic`, `PlacementResult`, `MediaAsset`, `ContentCategory`, `ContentTag`, `ContentIssueReport`, `Team`, `TeamMember`, `LeaderboardEntry`, `SpeechAudioAsset` | `ILanguageRegistryReader`, `IPublishedLessonCatalogReader`, `IPrivatePracticeSessionLauncher`, `ISpeechAudioCacheStore` |
| **Ai** | `ai` / `AiDbContext` | `AgentVersion`, `AiQuota`, `UsageReservation`, `AiExecutionLog`, `AiSafetyReport`, `TranslationHistory`, `AiConversation`, `AiMessage`, `ExerciseGenerationJob`, `RoleplaySession`, `RoleplayMessage`, `WritingReview`, `StudyPlan`, `StudyPlanItem`, `SpeechAttempt`, `KnowledgeChunk` (RAG) | `AiAgentKeys`, DTO для перекладу/тьютора/генератора/рольових ігор/письма/плану/вимови |
| **Billing** | `billing` / `BillingDbContext` | `BillingPlan`, `BillingCustomer`, `Subscription`, `Invoice` (SQL sequence `LL-YYYY-NNNNNN`), `WithdrawalConsent`, `BillingWebhookEvent` | Спільні коди планів `PlanCodes` (`free`, `pro`, `team`), синхронізація плану через `IUserBillingPlanSync` |

---

## 3. Спільна інфраструктура та EF Core інтерсептори

Усі 4 `DbContext` реєструються через єдине розширення [`LangLabDbContextExtensions`](../src/backend/BuildingBlocks/LangLab.BuildingBlocks.Infrastructure/Persistence/LangLabDbContextExtensions.cs):

```csharp
var connectionString = LangLabDbContextExtensions.ResolveConnectionString(configuration);
services.AddDbContext<ContentDbContext>((sp, options) =>
    options.UseSqlServer(connectionString, sql =>
        sql.MigrationsHistoryTable(ContentSchema.MigrationsHistoryTable, ContentSchema.Name))
    .AddLangLabInterceptors(sp));
```

Підключені інтерсептори для кожного модуля:
1. **`AuditingSaveChangesInterceptor`** — автоматично проставляє `CreatedAtUtc` / `UpdatedAtUtc` через `IClock`.
2. **`SoftDeleteSaveChangesInterceptor`** — перехоплює видалення `ISoftDeletable` сутностей.
3. **`DomainEventsAndOutboxInterceptor`** — серіалізує інтеграційні події у таблицю `OutboxMessages`.
4. **`SlowQueryDbCommandInterceptor`** — логує повільні SQL-команди з кореляцією `traceId`.

---

## 4. Життєвий цикл HTTP-запиту (Middleware & Filters Pipeline)

```mermaid
flowchart LR
    Req["HTTP Запит"]
    FH["ForwardedHeaders\n(ForwardLimit=1,\nRFC1918 + CGNAT)"]
    Trace["RequestTraceLoggingMiddleware\nX-Trace-Id + OTel Metrics\n+ PrivacyLogSanitizer"]
    Ex["GlobalExceptionHandler\nValidation->400, BadHttp->400,\nConcurrency->409, Else->500"]
    Static["StaticFiles (wwwroot SPA)"]
    RL["RateLimiter\npublic-auth / public-demo"]
    Auth["UseAuthentication\nJWT + CredentialsVersion check"]
    Authz["UseAuthorization\nRBAC Policies"]
    Filters["Endpoint Filters\nRequireAuthenticatedUser\nOriginCsrfEndpointFilter\nRequireEntitlement"]
    Handler["Application Handler\nOutcome<T>"]
    Mapper["ApiOutcomeMapper\n200/201/204 або RFC 7807\napplication/problem+json"]

    Req --> FH --> Trace --> Ex --> Static --> RL --> Auth --> Authz --> Filters --> Handler --> Mapper
```

### Єдині стандарти Minimal API
- **Автентифікація юзера без копіпасту:** [`RequireAuthenticatedUserEndpointFilter`](../src/backend/LangLab.Api/Http/RequireAuthenticatedUserEndpointFilter.cs) (`.RequireAuthenticatedUser()`) перевіряє `ICurrentUser.UserId` до виклику лямбди й кешує `Guid` у `httpContext.GetRequiredUserId()`.
- **Платні можливості:** `.RequireEntitlement(EntitlementKeys.*)` через [`RequireEntitlementEndpointFilter`](../src/backend/LangLab.Api/Http/RequireEntitlementEndpointFilter.cs) повертає `403 Forbidden` у форматі `ProblemDetails` із полями `code: "entitlement.required"`, `requiredEntitlement`, `requiredPlan`, `currentPlan`.
- **Помилки:** усі хендлери повертають `Outcome<T>` (`OneOf<T, DomainFailure>`), що трансформується через `outcome.ToHttpResult(httpContext, ...)` у RFC 7807 `ProblemDetails` з `traceId`, `code` та `errors`.

---

## 5. Карта API-ендпоінтів (`LangLab.Api/Endpoints/`)

| Категорія | Файли ендпоінтів | Основні маршрути |
|---|---|---|
| **Автентифікація & Безпека** | `AuthEndpoints.cs`, `SessionEndpoints.cs`, `MfaAndExternalAuthEndpoints.cs`, `PrivacyEndpoints.cs` | `/api/auth/*`, `/api/me`, `/api/me/entitlements`, `/api/me/sessions/*`, `/api/me/mfa/*`, `/api/auth/oidc/*`, `/api/me/data-requests/*` |
| **Профіль & Нотифікації** | `ProfileEndpoints.cs`, `NotificationEndpoints.cs` | `/api/me/profile`, `/api/me/languages/*`, `/api/me/reminders/*`, `/api/public/unsubscribe` |
| **Публічне демо & Каталог** | `LanguageEndpoints.cs`, `CatalogEndpoints.cs`, `PublicDemoEndpoints.cs`, `OfflineEndpoints.cs` | `/api/languages`, `/api/courses`, `/api/courses/{slug}`, `/api/lessons/{id}`, `/api/public/demo/*`, `/api/offline/*` |
| **Навчальний цикл** | `ProgressEndpoints.cs`, `PracticeEndpoints.cs`, `VocabularyEndpoints.cs`, `GrammarEndpoints.cs`, `PlacementEndpoints.cs`, `GamificationEndpoints.cs` | `/api/me/progress/*`, `/api/practice/*`, `/api/me/vocabulary/*`, `/api/lexemes/lookup`, `/api/grammar/*`, `/api/placement/*`, `/api/me/gamification/*` |
| **Спільнота & Команди** | `LeaderboardEndpoints.cs`, `TeamEndpoints.cs` | `/api/leaderboards/*`, `/api/teams/*` |
| **AI-студія & RAG** | `AiEndpoints.cs` + `Endpoints/Ai/` (`TutorAndGenerator`, `RoleplayAndWriting`, `StudyPlanAndSpeaking`), `AiRagWorkflowEndpoints.cs`, `Hubs/AiTutorHub.cs` | `/api/ai/translations`, `/api/ai/conversations/*`, `/api/ai/exercise-sets/*`, `/api/ai/roleplays/*`, `/api/ai/writing-reviews/*`, `/api/me/study-plans/*`, `/api/ai/speech-attempts/*`, `/api/ai/placement-test/*`, `/api/ai/knowledge/*`, SignalR `/hubs/ai-tutor` |
| **Озвучення (TTS)** | `SpeechEndpoints.cs` | `/api/speech/voices`, `/api/speech/synthesize`, `/api/admin/speech/prewarm` |
| **Білінг** | `BillingEndpoints.cs` | `/api/billing/plans`, `/api/billing/checkout`, `/api/billing/portal`, `/api/billing/subscription`, `/api/billing/invoices/*`, `/api/billing/webhooks/stripe` |
| **Адмін-консоль** | `AdminCourseEndpoints`, `AdminModuleEndpoints`, `AdminLessonEndpoints`, `AdminExerciseEndpoints`, `AdminMediaEndpoints`, `AdminContentOpsEndpoints`, `AdminCourseStudioEndpoints`, `AdminTaxonomyEndpoints`, `AdminUserEndpoints`, `AdminAnalyticsEndpoints`, `AdminAiEndpoints`, `AdminSystemOpsEndpoints` | `/api/admin/courses/*`, `/api/admin/modules/*`, `/api/admin/lessons/*`, `/api/admin/exercises/*`, `/api/admin/media/*`, `/api/admin/content-ops/*`, `/api/admin/course-studio/*`, `/api/admin/users/*`, `/api/admin/analytics/*`, `/api/admin/ai/*`, `/api/admin/system/*` |

---

## 6. AI-шлюз (`AgentRunner`) та контроль квот

Усі 8 AI-агентів проходять через централізований [`AgentRunner`](../src/backend/Modules/Ai/LangLab.Ai.Application/Gateway/AgentRunner.cs):

```mermaid
sequenceDiagram
    participant Client as Angular SPA
    participant Api as AiEndpoints / AiTutorHub
    participant Runner as AgentRunner
    participant Repo as EfAiRepository (256-stripe lock)
    participant LLM as AzureAgentFrameworkProvider / MockLlmProvider

    Client->>Api: Запит + X-Idempotency-Key
    Api->>Runner: ExecuteAsync(request, traceId)
    Runner->>Runner: 1. Input Moderation & Prompt Injection Guard
    Runner->>Repo: 2. TryReserveBudgetAsync (ідемпотентність + квота токенів/витрат)
    alt Повторний requestId (Committed)
        Repo-->>Runner: IdempotentReplay (cached ResultJson)
        Runner-->>Client: Миттєва відповідь без виклику LLM
    else Бюджет зарезервовано
        Runner->>Runner: 3. Завантаження активної версії AgentVersion + рендер промпта
        Runner->>LLM: 4. CompleteStructuredAsync (JSON schema)
        LLM-->>Runner: Відповідь + фактичні Input/Output токени
        Runner->>Runner: 5. Output Safety & System-Prompt Leak Check
        Runner->>Repo: 6. CommitReservationAsync + AiExecutionLog
        Runner-->>Client: Результат + оновлена квота
    end
```

> **Concurrency без витоків пам’яті:** `EfAiRepository` використовує фіксований 256-елементний пул `SemaphoreSlim` (хеш за `userId:agentKey:periodKey`) замість нескінченного словника, і робить `ReloadAsync` при конфліктах оновлення.

---

## 7. Дворівневий content-addressed кеш TTS (`SpeechSynthesisService`)

```mermaid
flowchart LR
    Req["POST /api/speech/synthesize\n(text, language, voice)"]
    Hash["SHA-256(locale | voice | cleanedText)"]
    L1{"L1: HybridCache\n(RAM, 24h)"}
    L2{"L2: SQL Server\ncontent.SpeechAudioAssets"}
    L3["L3: TTS Provider\nPiper (Dev) / Azure Speech (Prod)\nXML-escaped SSML"]
    Save["Зберегти у L2 + L1\n(порожній [] НЕ кешується!)"]
    Resp["audio/mpeg (MP3)"]

    Req --> Hash --> L1
    L1 -->|HIT| Resp
    L1 -->|MISS| L2
    L2 -->|HIT| Resp
    L2 -->|MISS| L3
    L3 -->|bytes > 0| Save --> Resp
    L3 -->|помилка / 0 байт| Evict["RemoveAsync з L1"]
```

---

## 8. Фонові сервіси та CLI-інструменти

### Фонові воркери (`BackgroundService`)
- **`IdentityOutboxBackgroundService`** — обробляє `identity.OutboxMessages` та надсилає листи через `MailKitEmailSender` (верифікація, скидання пароля) із дедуплікацією через `ProcessedMessages`.
- **`DataRetentionHostedService`** — періодично очищає прострочені токени, сесії та архіви експорту згідно з політикою GDPR.
- **`ReminderDispatchHostedService`** — раз на 15 хв перевіряє налаштування нагадувань з урахуванням часових поясів (включно з переходом через північ) та ізольованою обробкою помилок по кожному користувачу.

### CLI-інструменти (`src/backend/tools/`)
- **`LangLab.Migrator`** — застосовує міграції всіх 4 `DbContext` і запускає ідемпотентні сідери (ролі, мови, плани, AI-агенти, bootstrap admin).
- **`LangLab.ContentImporter`** — імпортує та збагачує курси/модулі/уроки/вправи/лексеми з `SeedData/spanish/` (підтримує `--dry-run`, `--publish`, `--level`, `--connection` і токен Azure Entra ID через `LANGLAB_SQL_ACCESS_TOKEN`).
