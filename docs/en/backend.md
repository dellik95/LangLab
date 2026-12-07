# Backend Technical Reference (.NET 11 / C# 15)

**Language / Мова:** [Українська](../backend.md) | **English**

The **LangLab** backend is built on **.NET 11 (C# 15)** as a modular monolith in [`src/backend/LangLab.slnx`](../../src/backend/LangLab.slnx) (28 projects: `BuildingBlocks`, 4 domain modules, `LangLab.Api`, 2 CLI tools, and 6 test projects).

---

## 1. Project & Module Layout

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
├── LangLab.Api/                               # Composition Root, Minimal APIs (36 groups), SignalR, Middleware, Speech, Analytics
├── LangLab.Api.Tests/                         # Integration, contract, privacy & TTS cache tests
└── tools/
    ├── LangLab.Migrator/                      # Idempotent EF Core migration runner + baseline seed
    └── ContentImporter/                       # CLI importer for courses/modules/lessons/exercises/lexemes from JSON
tests/architecture/LangLab.ArchitectureTests/  # NetArchTest layer & 4-module isolation suite
```

---

## 2. Domain Modules & Data Ownership

| Module | SQL Schema / DbContext | Core Entities | Cross-Module Contracts (`*.Contracts`) |
|---|---|---|---|
| **Identity** | `identity` / `IdentityDbContext` | `User`, `UserProfile`, `UserLanguageProfile`, `Role`, `RoleAssignment`, `RefreshSession`, `SecurityToken`, `ExternalLogin`, `MfaCredential`, `MfaRecoveryCode`, `MfaLoginChallenge`, `OidcAuthState`, `UserConsent`, `DataRequest`, `AuditEntry`, `ReminderPreference`, `ReminderDelivery`, `PushSubscription`, `SystemSetting`, `FeatureFlag`, `SystemJobRun`, `OutboxMessage` | `IUserLearningContextReader`, `IUserBillingPlanSync`, `AuthorizationPolicies`, `IdentityRoles` |
| **Content** | `content` / `ContentDbContext` | `Language`, `Course` (incl. `Program`), `Module`, `Lesson` (`ContentJson` v2 + `IsDemoPreview`), `Exercise`, `ExerciseSession`, `ExerciseAttempt`, `UserMistake`, `CourseEnrollment`, `LessonProgress`, `LearningActivity`, `UserStreak`, `Achievement`, `Lexeme`, `UserWord`, `WordReviewState` (FSRS-5), `GrammarTopic`, `PlacementResult`, `MediaAsset`, `ContentCategory`, `ContentTag`, `ContentIssueReport`, `Team`, `TeamMember`, `LeaderboardEntry`, `SpeechAudioAsset` | `ILanguageRegistryReader`, `IPublishedLessonCatalogReader`, `IPrivatePracticeSessionLauncher`, `ISpeechAudioCacheStore` |
| **Ai** | `ai` / `AiDbContext` | `AgentVersion`, `AiQuota`, `UsageReservation`, `AiExecutionLog`, `AiSafetyReport`, `TranslationHistory`, `AiConversation`, `AiMessage`, `ExerciseGenerationJob`, `RoleplaySession`, `RoleplayMessage`, `WritingReview`, `StudyPlan`, `StudyPlanItem`, `SpeechAttempt`, `KnowledgeChunk` (RAG) | `AiAgentKeys`, DTOs for translator, tutor, generator, roleplay, writing, study plan & speaking |
| **Billing** | `billing` / `BillingDbContext` | `BillingPlan`, `BillingCustomer`, `Subscription`, `Invoice` (SQL sequence `LL-YYYY-NNNNNN`), `WithdrawalConsent`, `BillingWebhookEvent` | Shared `PlanCodes` (`free`, `pro`, `team`), plan sync via `IUserBillingPlanSync` |

---

## 3. Shared Persistence & EF Core Interceptors

All 4 module `DbContext`s wire connection strings and interceptors through [`LangLabDbContextExtensions`](../../src/backend/BuildingBlocks/LangLab.BuildingBlocks.Infrastructure/Persistence/LangLabDbContextExtensions.cs):
1. **`AuditingSaveChangesInterceptor`** — populates `CreatedAtUtc` / `UpdatedAtUtc` via `IClock`.
2. **`SoftDeleteSaveChangesInterceptor`** — converts removals of `ISoftDeletable` entities.
3. **`DomainEventsAndOutboxInterceptor`** — persists integration events into `OutboxMessages`.
4. **`SlowQueryDbCommandInterceptor`** — logs slow SQL commands with `traceId`.

---

## 4. HTTP Request Pipeline (Middleware & Endpoint Filters)

```mermaid
flowchart LR
    Req["HTTP Request"]
    FH["ForwardedHeaders\n(ForwardLimit=1,\nRFC1918 + CGNAT)"]
    Trace["RequestTraceLoggingMiddleware\nX-Trace-Id + OTel Metrics\n+ PrivacyLogSanitizer"]
    Ex["GlobalExceptionHandler\nValidation->400, BadHttp->400,\nConcurrency->409, Else->500"]
    Static["StaticFiles (wwwroot SPA)"]
    RL["RateLimiter\npublic-auth / public-demo"]
    Auth["UseAuthentication\nJWT + CredentialsVersion check"]
    Authz["UseAuthorization\nRBAC Policies"]
    Filters["Endpoint Filters\nRequireAuthenticatedUser\nOriginCsrfEndpointFilter\nRequireEntitlement"]
    Handler["Application Handler\nOutcome<T>"]
    Mapper["ApiOutcomeMapper\n200/201/204 or RFC 7807\napplication/problem+json"]

    Req --> FH --> Trace --> Ex --> Static --> RL --> Auth --> Authz --> Filters --> Handler --> Mapper
```

### Minimal API Standards
- **Zero-boilerplate user guard:** [`RequireAuthenticatedUserEndpointFilter`](../../src/backend/LangLab.Api/Http/RequireAuthenticatedUserEndpointFilter.cs) (`.RequireAuthenticatedUser()`) verifies `ICurrentUser.UserId` before entering route handlers and exposes `httpContext.GetRequiredUserId()`.
- **Plan gating:** `.RequireEntitlement(EntitlementKeys.*)` via [`RequireEntitlementEndpointFilter`](../../src/backend/LangLab.Api/Http/RequireEntitlementEndpointFilter.cs) returns RFC 7807 `403` with `code: "entitlement.required"`, `requiredEntitlement`, `requiredPlan`, `currentPlan`.
- **Uniform errors:** handlers return `Outcome<T>` (`OneOf<T, DomainFailure>`) mapped via `outcome.ToHttpResult(httpContext, ...)` into RFC 7807 `ProblemDetails` with `traceId`, `code`, and `errors`.

---

## 5. API Endpoint Map (`LangLab.Api/Endpoints/`)

| Area | Endpoint Files | Key Routes |
|---|---|---|
| **Auth & Security** | `AuthEndpoints`, `SessionEndpoints`, `MfaAndExternalAuthEndpoints`, `PrivacyEndpoints` | `/api/auth/*`, `/api/me`, `/api/me/entitlements`, `/api/me/sessions/*`, `/api/me/mfa/*`, `/api/auth/oidc/*`, `/api/me/data-requests/*` |
| **Profile & Notifications** | `ProfileEndpoints`, `NotificationEndpoints` | `/api/me/profile`, `/api/me/languages/*`, `/api/me/reminders/*`, `/api/public/unsubscribe` |
| **Public Demo & Catalog** | `LanguageEndpoints`, `CatalogEndpoints`, `PublicDemoEndpoints`, `OfflineEndpoints` | `/api/languages`, `/api/courses`, `/api/courses/{slug}`, `/api/lessons/{id}`, `/api/public/demo/*`, `/api/offline/*` |
| **Learning Loop** | `ProgressEndpoints`, `PracticeEndpoints`, `VocabularyEndpoints`, `GrammarEndpoints`, `PlacementEndpoints`, `GamificationEndpoints` | `/api/me/progress/*`, `/api/practice/*`, `/api/me/vocabulary/*`, `/api/lexemes/lookup`, `/api/grammar/*`, `/api/placement/*`, `/api/me/gamification/*` |
| **Community & Teams** | `LeaderboardEndpoints`, `TeamEndpoints` | `/api/leaderboards/*`, `/api/teams/*` |
| **AI Studio & RAG** | `AiEndpoints` + `Endpoints/Ai/` (`TutorAndGenerator`, `RoleplayAndWriting`, `StudyPlanAndSpeaking`), `AiRagWorkflowEndpoints`, `Hubs/AiTutorHub` | `/api/ai/translations`, `/api/ai/conversations/*`, `/api/ai/exercise-sets/*`, `/api/ai/roleplays/*`, `/api/ai/writing-reviews/*`, `/api/me/study-plans/*`, `/api/ai/speech-attempts/*`, `/api/ai/placement-test/*`, `/api/ai/knowledge/*`, SignalR `/hubs/ai-tutor` |
| **Speech (TTS)** | `SpeechEndpoints` | `/api/speech/voices`, `/api/speech/synthesize`, `/api/admin/speech/prewarm` |
| **Billing** | `BillingEndpoints` | `/api/billing/plans`, `/api/billing/checkout`, `/api/billing/portal`, `/api/billing/subscription`, `/api/billing/invoices/*`, `/api/billing/webhooks/stripe` |
| **Admin Console** | `AdminCourseEndpoints`, `AdminModuleEndpoints`, `AdminLessonEndpoints`, `AdminExerciseEndpoints`, `AdminMediaEndpoints`, `AdminContentOpsEndpoints`, `AdminCourseStudioEndpoints`, `AdminTaxonomyEndpoints`, `AdminUserEndpoints`, `AdminAnalyticsEndpoints`, `AdminAiEndpoints`, `AdminSystemOpsEndpoints` | `/api/admin/courses/*`, `/api/admin/modules/*`, `/api/admin/lessons/*`, `/api/admin/exercises/*`, `/api/admin/media/*`, `/api/admin/content-ops/*`, `/api/admin/course-studio/*`, `/api/admin/users/*`, `/api/admin/analytics/*`, `/api/admin/ai/*`, `/api/admin/system/*` |

---

## 6. AI Gateway (`AgentRunner`) & Quota Concurrency

```mermaid
sequenceDiagram
    participant Client as Angular SPA
    participant Api as AiEndpoints / AiTutorHub
    participant Runner as AgentRunner
    participant Repo as EfAiRepository (256-stripe lock)
    participant LLM as AzureAgentFrameworkProvider / MockLlmProvider

    Client->>Api: Request + X-Idempotency-Key
    Api->>Runner: ExecuteAsync(request, traceId)
    Runner->>Runner: 1. Input Moderation & Prompt Injection Guard
    Runner->>Repo: 2. TryReserveBudgetAsync (idempotency + token/spend quota)
    alt Idempotent replay (Committed)
        Repo-->>Runner: IdempotentReplay (cached ResultJson)
        Runner-->>Client: Cached response with 0 LLM calls
    else Budget reserved
        Runner->>Runner: 3. Load active AgentVersion + render prompt
        Runner->>LLM: 4. CompleteStructuredAsync (JSON schema)
        LLM-->>Runner: Response + actual token usage
        Runner->>Runner: 5. Output Safety & System-Prompt Leak Check
        Runner->>Repo: 6. CommitReservationAsync + AiExecutionLog
        Runner-->>Client: Result + updated quota
    end
```

---

## 7. Two-Tier Content-Addressed TTS Cache (`SpeechSynthesisService`)

```mermaid
flowchart LR
    Req["POST /api/speech/synthesize\n(text, language, voice)"]
    Hash["SHA-256(locale | voice | cleanedText)"]
    L1{"L1: HybridCache\n(RAM, 24h)"}
    L2{"L2: SQL Server\ncontent.SpeechAudioAssets"}
    L3["L3: TTS Provider\nPiper (Dev) / Azure Speech (Prod)\nXML-escaped SSML"]
    Save["Persist in L2 + L1\n(empty [] is NEVER cached!)"]
    Resp["audio/mpeg (MP3)"]

    Req --> Hash --> L1
    L1 -->|HIT| Resp
    L1 -->|MISS| L2
    L2 -->|HIT| Resp
    L2 -->|MISS| L3
    L3 -->|bytes > 0| Save --> Resp
    L3 -->|error / 0 bytes| Evict["RemoveAsync from L1"]
```

---

## 8. Background Services & CLI Tools

- **`IdentityOutboxBackgroundService`** — dispatches transactional outbox emails (`MailKitEmailSender`) with deduplication via `ProcessedMessages`.
- **`DataRetentionHostedService`** — purges expired tokens, sessions, and export archives according to GDPR retention schedules.
- **`ReminderDispatchHostedService`** — evaluates user study reminder schedules every 15 minutes with timezone & midnight-wraparound handling and per-user fault isolation.
- **`LangLab.Migrator` & `LangLab.ContentImporter`** — idempotent database migration/seeding and JSON curriculum ingestion (supporting Entra ID tokens via `LANGLAB_SQL_ACCESS_TOKEN`).
