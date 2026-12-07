# Архітектура LangLab

**Мова / Language:** **Українська** | [English](../en/architecture.md)

**LangLab** побудовано як **модульний моноліт** на **.NET 11 (C# 15)** та **Angular 22.3 (Tailwind CSS v4 + `@ngrx/signals`)**, який пакується в єдиний Docker-контейнер (ASP.NET Core API + Angular SPA із `wwwroot`) і розгортається в Azure (регіон `westeurope`) через Pulumi.

Така архітектура поєднує простоту розробки, мінімальну операційну вартість (FinOps free-first, scale-to-zero) та сувору ізоляцію бізнес-доменів, автоматично контрольовану тестами `NetArchTest`.

---

## 1. Системний контекст і високорівнева схема

```mermaid
flowchart TB
    User["Користувач (Web SPA / PWA / Capacitor Mobile)"]
    SPA["Angular 22.3 SPA\nSignals + Tailwind v4 + 75 Lazy Chunks\nIndexedDB Offline Cache + sw.js"]

    subgraph Container["Unified Monolith Container (LangLab.Api :8080)"]
        API["Minimal APIs (36 груп ендпоінтів)\nRate Limiting + CSRF + Auth + Entitlements"]
        Hubs["SignalR Hub (/hubs/ai-tutor)\nСтрімінг відповідей AI-тьютора"]
        BG["Hosted Background Services\nOutbox Email · Data Retention · Reminders"]
        TTS["SpeechSynthesisService\nL1 HybridCache -> L2 SQL -> L3 TTS"]
        Cache["HybridCache (L1 RAM + опційно L2 Redis)"]

        subgraph Modules["4 ізольовані доменні модулі (окремі DbContext та SQL-схеми)"]
            Identity["Identity\nschema: identity"]
            Content["Content\nschema: content"]
            Ai["Ai\nschema: ai"]
            Billing["Billing\nschema: billing"]
        end
    end

    SQL[("Azure SQL / SQL Server 2022\nEF Core 11 (4 схеми)")]
    Media[("Media Storage\nLocal App_Data / Azure Blob")]
    ExtAI["Azure OpenAI (swedencentral)\nабо MockLlmProvider у Dev"]
    ExtTTS["Piper Neural TTS (Dev)\nабо Azure AI Speech (Prod)"]
    Stripe["Stripe API / Webhooks\nабо DevPaymentGateway"]
    SMTP["SMTP / Mailpit (Dev)"]
    OTel["OpenTelemetry -> Application Insights / OTLP"]

    User --> SPA
    SPA -->|REST JSON + ProblemDetails| API
    SPA <-->|WebSocket| Hubs
    API --> Modules
    API --> Cache
    API --> TTS
    Hubs --> Ai
    BG --> Modules
    Modules --> SQL
    Content --> Media
    Ai --> ExtAI
    TTS --> ExtTTS
    Billing --> Stripe
    Identity --> SMTP
    Container -.->|Traces & Metrics| OTel
```

---

## 2. Структура шарів усередині кожного модуля (Clean Architecture)

Кожен із 4 модулів (`Identity`, `Content`, `Ai`, `Billing`) поділений на 4 незалежні проєкти:

```mermaid
flowchart BT
    Domain["*.Domain\nСутності, Value Objects, Enums, Константні правила\n(0 залежностей від EF Core / ASP.NET)"]
    Contracts["*.Contracts\nПублічні інтерфейси та DTO\nдля міжмодульної взаємодії"]
    App["*.Application\nHandlers, Use Cases, Порти репозиторіїв,\nOutcome / DomainFailure"]
    Infra["*.Infrastructure\nDbContext, Репозиторії, Зовнішні провайдери,\nEF Migrations, Retention Handlers"]
    Api["LangLab.Api\nComposition Root, Minimal API Endpoints,\nFilters, Middleware, SignalR Hubs"]

    App --> Domain
    App --> Contracts
    Infra --> App
    Infra --> Domain
    Infra --> Contracts
    Api --> Infra
    Api --> App
    Api --> Contracts
```

### Автоматично перевірювані правила ізоляції (`LangLab.ArchitectureTests`)

Тести у [`ModularMonolithArchitectureTests.cs`](../../tests/architecture/LangLab.ArchitectureTests/ModularMonolithArchitectureTests.cs) (**7/7 PASS** у CI) гарантують:
1. **`*.Domain`** не залежить від `Application`, `Infrastructure`, `LangLab.Api`, `EF Core`, `ASP.NET Core`.
2. **`*.Application`** не залежить від `Infrastructure`, `LangLab.Api`, `EF Core`.
3. **Повна ізоляція між усіма 4 модулями**:
   - `Identity` ↛ внутрішні шари `Content`, `Ai`, `Billing`
   - `Content` ↛ внутрішні шари `Identity`, `Ai`, `Billing`
   - `Ai` ↛ внутрішні шари `Identity`, `Content`, `Billing`
   - `Billing` ↛ внутрішні шари `Identity`, `Content`, `Ai`
4. Міжмодульна взаємодія відбувається **виключно** через `*.Contracts` (наприклад, `IUserLearningContextReader`, `IUserBillingPlanSync`, `ILanguageRegistryReader`, `IPrivatePracticeSessionLauncher`) або на рівні композиції в `LangLab.Api` (наприклад, `AdminAnalyticsService`, `PrivacyDataRequestService`).

---

## 3. Ключові архітектурні рішення

- **Один контейнер для API + SPA:** у продакшені Angular 22 збирається у `wwwroot/` контейнера `LangLab.Api`. Це прибирає CORS-складність, окремий Nginx-контейнер та подвійний деплой.
- **Спільні `BuildingBlocks`:** базові примітиви `Entity<TId>`, `Outcome<T>` / `DomainFailure`, `IClock`, `ICurrentUser`, `IEntitlementChecker`, `SharedHelpers` (`LanguageNormalization`, `HashingHelpers`, `LangLabJsonOptions`), та провайдер-агностичний `LangLabDbContextExtensions.AddLangLabInterceptors()` для єдиного підключення інтерсепторів в усіх 4 `DbContext`.
- **Безпека за замовчуванням:** короткоживучий Access JWT (15 хв) + `HttpOnly` Refresh Cookie з ротацією сімейств токенів і `CredentialsVersion`, `OriginCsrfEndpointFilter`, `RequireAuthenticatedUserEndpointFilter`, `RequireEntitlement`, rate limiting із довіреними приватними підмережами проксі.
- **Offline-first PWA для Pro+:** автоматичне фонове кешування опублікованих курсів у `IndexedDB` з TTL-оновленням, очищенням видалених курсів і чергою синхронізації прогресу без ручних кнопок.

---

## 4. Детальні документи та ADR

- [Технічний довідник бекенду](../backend.md) — модулі, БД-схеми, ендпоінти, кешування, TTS, фонові воркери.
- [Технічний довідник фронтенду](../frontend.md) — Angular 22, shells, lazy routing, інтерсептори, дизайн-система, PWA/Offline.
- [Безпека, автентифікація, права доступу та GDPR](../security-and-auth.md) — JWT, MFA, OIDC, RBAC, Entitlements, Stripe.
- [Опис доменних і реляційних моделей даних](domain-models.md) — ER-діаграма та таблиці.
- [ADR-001 · Технологічний стек](adr-001-tech-stack.md)
- [ADR-002 · Модульний моноліт і структура проєктів](adr-002-modular-monolith.md)
- [ADR-003 · Взаємодія між модулями та SignalR](adr-003-inter-module-communication.md)
- [ADR-004 · Мультимовні конвенції (R1–R8)](multi-language-conventions.md)
- [ADR-005 · Кешування та інтерсептори (EF Core & Angular)](adr-005-caching-and-interceptors.md)
