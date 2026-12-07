# System Architecture Overview

**Language / Мова:** [Українська](../architecture/README.md) | **English**

**LangLab** is designed as a **Modular Monolith** built with **.NET 11 (C# 15)** and **Angular 22.3 (Tailwind CSS v4 + `@ngrx/signals`)**, packaged as a single unified Docker container (ASP.NET Core API + Angular SPA served from `wwwroot`) and deployed to Azure (`westeurope`) via **Pulumi**.

This architecture combines the deployment simplicity and low FinOps footprint (scale-to-zero) of a monolith with strict domain boundaries continuously verified by `NetArchTest`.

---

## 1. System Context & High-Level Diagram

```mermaid
flowchart TB
    User["User (Web SPA / PWA / Capacitor Mobile)"]
    SPA["Angular 22.3 SPA\nSignals + Tailwind v4 + 75 Lazy Chunks\nIndexedDB Offline Cache + sw.js"]

    subgraph Container["Unified Monolith Container (LangLab.Api :8080)"]
        API["Minimal APIs (36 Endpoint Groups)\nRate Limiting + CSRF + Auth + Entitlements"]
        Hubs["SignalR Hub (/hubs/ai-tutor)\nReal-Time AI Tutor Streaming"]
        BG["Hosted Background Services\nOutbox Email · Data Retention · Reminders"]
        TTS["SpeechSynthesisService\nL1 HybridCache -> L2 SQL -> L3 TTS"]
        Cache["HybridCache (L1 RAM + optional L2 Redis)"]

        subgraph Modules["4 Isolated Domain Modules (Dedicated DbContexts & SQL Schemas)"]
            Identity["Identity\nschema: identity"]
            Content["Content\nschema: content"]
            Ai["Ai\nschema: ai"]
            Billing["Billing\nschema: billing"]
        end
    end

    SQL[("Azure SQL / SQL Server 2022\nEF Core 11 (4 schemas)")]
    Media[("Media Storage\nLocal App_Data / Azure Blob")]
    ExtAI["Azure OpenAI (swedencentral)\nor MockLlmProvider in Dev"]
    ExtTTS["Piper Neural TTS (Dev)\nor Azure AI Speech (Prod)"]
    Stripe["Stripe API / Webhooks\nor DevPaymentGateway"]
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

## 2. Clean Architecture Layering Inside Each Module

Each of the 4 modules (`Identity`, `Content`, `Ai`, `Billing`) is split into 4 independent assemblies:

```mermaid
flowchart BT
    Domain["*.Domain\nEntities, Value Objects, Enums, Domain Rules\n(Zero EF Core / ASP.NET dependencies)"]
    Contracts["*.Contracts\nPublic Interfaces & DTOs\nfor Inter-Module Communication"]
    App["*.Application\nHandlers, Use Cases, Repository Ports,\nOutcome / DomainFailure"]
    Infra["*.Infrastructure\nDbContext, Repositories, External Providers,\nEF Migrations, Retention Handlers"]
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

### Automated Architecture Enforcement (`LangLab.ArchitectureTests`)

[`ModularMonolithArchitectureTests.cs`](../../tests/architecture/LangLab.ArchitectureTests/ModularMonolithArchitectureTests.cs) (**7/7 PASS** in CI) enforces:
1. **`*.Domain`** has zero references to `Application`, `Infrastructure`, `LangLab.Api`, `EF Core`, or `ASP.NET Core`.
2. **`*.Application`** has zero references to `Infrastructure`, `LangLab.Api`, or `EF Core`.
3. **Full 4-way module isolation**:
   - `Identity` ↛ internal layers of `Content`, `Ai`, `Billing`
   - `Content` ↛ internal layers of `Identity`, `Ai`, `Billing`
   - `Ai` ↛ internal layers of `Identity`, `Content`, `Billing`
   - `Billing` ↛ internal layers of `Identity`, `Content`, `Ai`
4. Cross-module calls occur strictly through `*.Contracts` (`IUserLearningContextReader`, `IUserBillingPlanSync`, `ILanguageRegistryReader`, `IPrivatePracticeSessionLauncher`) or composition-root services in `LangLab.Api` (`AdminAnalyticsService`, `PrivacyDataRequestService`).

---

## 3. Core Architectural Decisions

- **Single Monolith Container (API + SPA):** Angular 22 builds into `wwwroot/` of `LangLab.Api`, removing CORS overhead and eliminating a separate frontend web server container.
- **Shared `BuildingBlocks`:** reusable `Entity<TId>`, `Outcome<T>` / `DomainFailure`, `IClock`, `ICurrentUser`, `IEntitlementChecker`, `SharedHelpers` (`LanguageNormalization`, `HashingHelpers`, `LangLabJsonOptions`), and provider-agnostic `LangLabDbContextExtensions.AddLangLabInterceptors()` wired across all 4 `DbContext`s.
- **Security by Default:** short-lived Access JWT (15 min) + `HttpOnly` Refresh Cookie with token-family reuse detection and `CredentialsVersion`, `OriginCsrfEndpointFilter`, `RequireAuthenticatedUserEndpointFilter`, `RequireEntitlement`, and proxy-constrained rate limiting.
- **Automatic Offline-First PWA (Pro+):** background `IndexedDB` caching of published courses with 15-min freshness TTL, stale-course pruning, and offline progress sync queue without manual cache buttons.

---

## 4. Related Deep-Dive Guides
- [Backend Technical Reference](backend.md)
- [Frontend Technical Reference](frontend.md)
- [Security, Auth, RBAC & GDPR](security-and-auth.md)
- [CI/CD, Azure Infrastructure & Operations](operations-and-ci-cd.md)
- [Developer Guide & Standards](development-guide.md)
