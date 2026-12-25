# Технічний довідник бекенду (.NET 11 / C# 15)

**Мова / Language:** **Українська** | [English](en/backend.md)

Бекенд **LangLab** реалізовано на **.NET 11 (C# 15)** як **Modular Monolith + Vertical Slice Architecture (VSA)** у рішенні [`src/backend/LangLab.slnx`](../src/backend/LangLab.slnx) (61 проєкт: `/Host/`, `/BuildingBlocks/`, 10 доменних модулів у `/Modules/`, `/Tools/` та `/Tests/`).

---

## 1. Організація проєктів і модулів

```text
src/backend/
├── BuildingBlocks/
│   ├── LangLab.BuildingBlocks.Domain          # Entity<TId>, Outcome<T>, DomainFailure (+ UpstreamErrorKind), LanguageCode
│   ├── LangLab.BuildingBlocks.Application     # IClock, ICurrentUser, IEntitlementChecker, IEmailSender, IModuleDependencyHealthProbe
│   ├── LangLab.BuildingBlocks.Presentation    # IEndpoint, MapModuleEndpoints(), ApiOutcomeMapper, Filters, MultipartUpload, ApiTags
│   ├── LangLab.BuildingBlocks.Observability   # OpenTelemetry Tracing/Metrics (AddLangLabTelemetry), PrivacyLogSanitizer
│   └── LangLab.BuildingBlocks.Infrastructure  # EF Interceptors, LangLabDbContextExtensions, Outbox, HybridCache, Clock
├── Modules/
│   ├── Identity/      (Contracts, Domain, Application [Features/* + IEndpoint], Infrastructure, Tests)  # schema: identity
│   ├── Notifications/ (Contracts, Domain, Application [Features/* + IEndpoint], Infrastructure, Tests)  # schema: notifications
│   ├── Content/       (Contracts, Domain, Application [Features/{Curriculum,Learning}/* + IEndpoint], Infrastructure, Tests)  # schema: content
│   ├── Placement/     (Contracts, Domain, Application [Features/* + IEndpoint], Infrastructure, Tests)  # schema: placement
│   ├── Speech/        (Contracts, Domain, Application [Features/* + IEndpoint], Infrastructure, Tests)  # schema: speech
│   ├── Community/     (Contracts, Domain, Application [Features/* + IEndpoint], Infrastructure, Tests)  # schema: community
│   ├── Ai/            (Contracts, Domain, Application [Features/* + IEndpoint + AiTutorHub], Infrastructure, Tests)  # schema: ai
│   ├── Knowledge/     (Contracts, Domain, Application [Features/* + IEndpoint], Infrastructure, Tests)  # schema: knowledge
│   ├── Translation/   (Contracts, Domain, Application [Features/* + IEndpoint], Infrastructure, Tests)  # schema: translation
│   └── Billing/       (Contracts, Domain, Application [Features/* + IEndpoint], Infrastructure, Tests)  # schema: billing
├── LangLab.Api/                               # Тонкий Host (/Host/): Composition Root, Middleware, Cross-Module Read Aggregators (Contracts only)
├── LangLab.Api.Tests/                         # Інтеграційні, контрактні (ApiSurfaceTests) та SQL Testcontainers тести
└── tools/
    ├── LangLab.Migrator/                      # Ідемпотентний раннер EF Core міграцій + початковий seed (10 схем)
    ├── LangLab.Recovery/                      # Інструмент діагностики й відновлення консистентності даних
    └── ContentImporter/                       # CLI-імпортер курсів/модулів/уроків/вправ/лексем із JSON
tests/architecture/LangLab.ArchitectureTests/  # NetArchTest + Roslyn правила Modular Monolith, VSA, ізоляції Host та схем EF
```

---

## 2. Десять доменних модулів та їх відповідальність

| Модуль | SQL-схема / DbContext | Ключові сутності | Міжмодульні контракти (`*.Contracts`) |
|---|---|---|---|
| **Identity** | `identity` / `IdentityDbContext` | `User`, `UserProfile`, `UserLanguageProfile`, `Role`, `RoleAssignment`, `RefreshSession`, `SecurityToken`, `ExternalLogin`, `MfaCredential`, `MfaRecoveryCode`, `MfaLoginChallenge`, `OidcAuthState`, `UserConsent`, `DataRequest`, `AuditEntry`, `SystemSetting`, `FeatureFlag`, `SystemJobRun`, `OutboxMessage` | `IUserLearningContextReader`, `IUserBillingPlanSync`, `ICommunityProfileReader`, `INotificationRecipientReader`, `AuthorizationPolicies`, `IdentityRoles` |
| **Notifications** | `notifications` / `NotificationsDbContext` | `ReminderPreference`, `ReminderDelivery`, `PushSubscription`, `OutboxMessage`, `ProcessedMessage`, `DeletionReceipt` | Споживає `INotificationRecipientReader` (`Identity.Contracts`) та `IEmailSender` (`BuildingBlocks.Application`) |
| **Content** | `content` / `ContentDbContext` | `Language`, `Course`, `Module`, `Lesson` (`ContentJson` v2 + `IsDemoPreview`), `Exercise`, `ExerciseSession`, `ExerciseAttempt`, `UserMistake`, `CourseEnrollment`, `LessonProgress`, `LearningActivity`, `UserStreak`, `Achievement`, `Lexeme`, `UserWord`, `WordReviewState` (FSRS-5), `GrammarTopic`, `MediaAsset`, `ContentCategory`, `ContentTag`, `ContentIssueReport` | `ILanguageRegistryReader`, `IPublishedLessonCatalogReader`, `ISpeechSourceCatalogReader`, `ILearningMetricsReader`, `IPrivatePracticeSessionLauncher`, `ICatalogStatistics` |
| **Placement** | `placement` / `PlacementDbContext` | `PlacementAttempt`, `PlacementAnswer`, `OutboxMessage`, `ProcessedMessage`, `DeletionReceipt` | `IPlacementAssessor`, `PlacementFeedback` |
| **Speech** | `speech` / `SpeechDbContext` | `SpeechAudioAsset`, `SpeechGeneration`, `OutboxMessage`, `ProcessedMessage`, `DeletionReceipt` | `ISpeechSynthesizer`, `SpeechPlaybackUrl`, `SynthesizeSpeechRequest`, `SpeechPrewarmResultDto` |
| **Community** | `community` / `CommunityDbContext` | `Team`, `TeamMember`, `TeamInvitation`, `TeamCourseAssignment`, `LeaderboardOptIn`, `GroupChallenge`, `OutboxMessage`, `ProcessedMessage`, `DeletionReceipt` | Споживає `ICommunityProfileReader` (`Identity.Contracts`) та `ILearningMetricsReader` (`Content.Contracts`) |
| **Ai** | `ai` / `AiDbContext` | `AgentVersion`, `AiQuota`, `UsageReservation`, `AiExecutionLog`, `AiSafetyReport`, `AiConversation`, `AiMessage`, `GenerationJob`, `GeneratedExercise`, `RoleplaySession`, `WritingReview`, `StudyPlan`, `StudyPlanItem`, `SpeechAttempt`, `AgentWorkflowRun` | `IAiTranslatorAgent`, `IAiContentModerator`, `AiChatStatus`, `AiEmbeddingSettings`, `IAiAnalyticsReader`, `IAiExerciseGrader`, `IAiCourseArchitect` |
| **Knowledge** | `knowledge` / `KnowledgeDbContext` | `KnowledgeChunk`, `OutboxMessage`, `ProcessedMessage`, `DeletionReceipt` | `IKnowledgeRetriever`, `IKnowledgeIndexSynchronizer`, `IKnowledgeStatsReader` |
| **Translation** | `translation` / `TranslationDbContext` | `TranslationEntry`, `TranslationAttempt`, `TranslationAdmissionState`, `TranslationProviderSettings`, `PendingGeneration`, `OutboxMessage`, `ProcessedMessage`, `DeletionReceipt` | `IContextualTranslator`, `ITranslationOperations`, `ITranslationUsageReader` |
| **Billing** | `billing` / `BillingDbContext` | `BillingPlan`, `BillingCustomer`, `Subscription`, `Invoice` (SQL sequence `LL-YYYY-NNNNNN`), `WithdrawalConsent`, `BillingWebhookEvent` | Спільні коди планів `PlanCodes` (`free`, `pro`, `ultra`, `team`), синхронізація плану через `IUserBillingPlanSync` |

---

## 3. Спільна інфраструктура та EF Core інтерсептори

Усі 10 `DbContext` реєструються через єдине розширення [`LangLabDbContextExtensions`](../src/backend/BuildingBlocks/LangLab.BuildingBlocks.Infrastructure/Persistence/LangLabDbContextExtensions.cs):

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
| **AI-студія & RAG** | `AiEndpoints.cs` + `Endpoints/Ai/` (`TutorAndGenerator`, `RoleplayAndWriting`, `StudyPlanAndSpeaking`), `AiRagWorkflowEndpoints.cs`, `Hubs/AiTutorHub.cs` | `/api/ai/translations`, `/api/ai/conversations/*`, `/api/ai/exercise-sets/*`, `/api/ai/roleplays/*`, `/api/ai/writing-reviews/*`, `/api/me/study-plans/*`, `/api/ai/speech-attempts/*`, `/api/ai/knowledge/*`, SignalR `/hubs/ai-tutor` |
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
    participant Repo as AiRepository
    participant LLM as AgentFrameworkChatProvider / MockLlmProvider

    Client->>Api: Запит та його ідентифікатор
    Api->>Runner: RunStructuredAsync
    Runner->>Runner: Версія агента, шаблон, вхідна модерація
    Runner->>Repo: TryReserveBudgetAsync
    alt Той самий запит уже завершено
        Repo-->>Runner: Збережений результат
        Runner-->>Client: Відповідь із квитанції
    else Та сама спроба ще виконується
        Runner-->>Client: 409 ai.request_in_progress
    else Створено резерв
        Runner->>LLM: CompleteStructuredAsync
        LLM-->>Runner: Відповідь та фактичне споживання
        Runner->>Runner: Перевірка безпеки та схеми
        Runner->>Repo: CommitReservationAsync
        Runner-->>Client: Перевірений результат
    end
```

Квота й резерв змінюються разом з оптимістичною перевіркою версії. Збій журналу після успішного commit не скасовує списання. У Tutor та Roleplay паралельний повтор залишає першу спробу активною. При відповіді провайдера `429 ai.provider_rate_limited` резерв звільняється. Повтор того самого повідомлення створить нову спробу. Після завершення Roleplay клієнт може отримати попередню відповідь за тим самим ID і текстом.

Аудит перекладів використовує Outbox модуля Ai. Перед розгортанням API застосуйте `LinkTurnsAndTrackVectorDelivery`, потім `ScheduleTranslationAudit`. Воркери звіряють час наступної спроби в SQL. Identity розпізнає повтор за ID події.

---

## 7. Дворівневий content-addressed кеш TTS (`SpeechSynthesisService`)

```mermaid
flowchart LR
    Req["POST /api/speech/synthesize\n(text, language, voice)"]
    Hash["SHA-256(locale | voice | cleanedText)"]
    L1{"L1: HybridCache\n(RAM, 24h)"}
    L2{"L2: SQL Server\nspeech.SpeechAudioAssets"}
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

  Режим `--dry-run` показує ті самі рішення для каталогу, що й запис на незміненій базі. Курси, модулі, уроки й локалізації фіксуються однією транзакцією. Збагачення вправами й лексемами запускається після її завершення. Після переривання повторіть команду з тим самим пакетом.

  Відсутність уроку або модуля у файлі не архівує його. Для архівування вкажіть `archiveSourceKeys` у відповідному елементі `courses.json`. Для модуля додайте також ключі всіх його активних уроків. Перевірте список у попередньому перегляді. Фільтр окремого рівня вимикає архівування. Для окремого пакета локальні ресурси мають бути в `public` поряд із маніфестом. У репозиторії також перевіряється `src/frontend/langlab-web/public`.
