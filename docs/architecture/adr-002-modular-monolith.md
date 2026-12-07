# ADR-002: Модульний моноліт, структура проєктів та межі модулів

**Статус:** Прийнято  
**Пов’язані задачі:** `#9`, `#57`, `#58`, `#59`, `#107`

## Контекст

Платформа має 6 чітких бізнес-доменів (автентифікація, контент, навчання/практика, AI, білінг, адміністрування). Мікросервіси на старті створюють надмірні операційні витрати, а «велика куля бруду» швидко зробить мультимовність і нові фічі непідтримуваними.

## Рішення: Модульний моноліт із жорсткими межами

Кожен бізнес-модуль є ізольованим вертикальним блоком із власними шарами **Clean Architecture** та власною схемою в SQL Server.

### 1. Структура репозиторію

```text
LangLab/
├── docs/                                # ADR, дизайн-система, функціональні специфікації
├── infrastructure/
│   ├── local/                           # docker-compose.yml (SQL Server, Mailpit, Redis)
│   └── pulumi/                          # Pulumi.yaml, Pulumi.staging.yaml, Pulumi.prod.yaml
├── tests/
│   ├── architecture/                    # LangLab.ArchitectureTests (NetArchTest)
│   └── e2e/                             # Playwright + @axe-core/playwright + ai-eval
└── src/
    ├── backend/
    │   ├── LangLab.slnx
    │   ├── LangLab.Api/                 # Composition root, HTTP endpoints, SignalR hubs, Hangfire setup
    │   ├── BuildingBlocks/
    │   │   ├── LangLab.BuildingBlocks.Domain/         # Entity, ValueObject, IDomainEvent, Result
    │   │   ├── LangLab.BuildingBlocks.Application/    # ICommand/IQuery, Validation, IOutboxWriter, IClock
    │   │   └── LangLab.BuildingBlocks.Infrastructure/ # EF interceptors, Outbox, Hangfire, OpenTelemetry
    │   └── Modules/
    │       ├── Identity/
    │       │   ├── LangLab.Identity.Contracts/        # Публічні DTO, інтерфейси запитів, IntegrationEvents
    │       │   ├── LangLab.Identity.Domain/           # User, Role, RefreshSession, UserProfile, UserConsent
    │       │   ├── LangLab.Identity.Application/      # Register, Login, Profile, Onboarding, GdprExport
    │       │   └── LangLab.Identity.Infrastructure/   # IdentityDbContext (schema: identity), Email, Bootstrap
    │       ├── Content/
    │       │   ├── LangLab.Content.Contracts/
    │       │   ├── LangLab.Content.Domain/            # Language, Course, Module, Lesson, Lexeme, GrammarTopic
    │       │   ├── LangLab.Content.Application/       # Courses CRUD, Publishing, Import, Media, TTS
    │       │   └── LangLab.Content.Infrastructure/    # ContentDbContext (schema: content), Blob, TtsAdapter
    │       ├── Learning/
    │       │   ├── LangLab.Learning.Contracts/
    │       │   ├── LangLab.Learning.Domain/           # Enrollment, Exercise, Session, UserWord, FSRS, Xp, Mistake
    │       │   ├── LangLab.Learning.Application/      # Practice, Normalizers, Progress, SRS, Achievements
    │       │   └── LangLab.Learning.Infrastructure/   # LearningDbContext (schema: learning)
    │       ├── Ai/
    │       │   ├── LangLab.Ai.Contracts/
    │       │   ├── LangLab.Ai.Domain/                 # AgentVersion, AiConversation, TranslationEntry, Scenario
    │       │   ├── LangLab.Ai.Application/            # Gateway, PromptRenderer, Translator, Tutor, Safety
    │       │   └── LangLab.Ai.Infrastructure/         # AiDbContext (schema: ai), AgentFramework, MockLlm
    │       ├── Billing/
    │       │   ├── LangLab.Billing.Contracts/
    │       │   ├── LangLab.Billing.Domain/            # Plan, Subscription, Entitlement, Invoice
    │       │   ├── LangLab.Billing.Application/       # Checkout, Webhooks, Refunds, EuVat
    │       │   └── LangLab.Billing.Infrastructure/    # BillingDbContext (schema: billing), PaymentAdapter
    │       └── Administration/
    │           ├── LangLab.Administration.Application/ # Агрегація огляду, аналітики, журналу аудиту
    │           └── LangLab.Administration.Infrastructure/
    └── frontend/
        └── langlab-web/                 # Angular 22.3 + Tailwind CSS v4 + CDK + Transloco
            ├── public/i18n/             # uk.json, en.json
            └── src/app/
                ├── core/                # auth, session, api-client, signalr, i18n, theme, guards
                ├── shared/ui/           # button, field, card, dialog, table, feedback, char-palette, word-popover
                ├── layouts/             # public/, student/, admin/
                └── features/            # landing, auth, onboarding, catalog, lesson, practice, vocabulary, ai, admin
```

### 2. Тактичні патерни DDD + Clean Architecture

Кожен модуль реалізує **DDD (Domain-Driven Design)** поверх **Clean Architecture**:

- **Інкапсуляція спільних полів у базових моделях (`LangLab.BuildingBlocks.Domain`):**
  - `Entity<TId>` — `Id` (UUIDv7), рівність за ідентифікатором, інкапсульована колекція `_domainEvents`.
  - `AggregateRoot<TId> : Entity<TId>` — єдина точка входу для змін і репозиторіїв.
  - `AuditableAggregateRoot<TId>` / `AuditableEntity<TId>` — інкапсулюють спільні поля `CreatedAtUtc`, `CreatedBy`, `UpdatedAtUtc`, `UpdatedBy` та токен оптимістичної конкурентності `RowVersion` (заповнюються автоматично EF-інтерсептором `AuditingInterceptor` через `IClock` та `ICurrentUser`, не вручну в кожному хендлері).
  - `ISoftDeletable` — спільний контракт `DeletedAtUtc` / `DeletedBy` із глобальним EF Core query filter там, де потрібне м’яке видалення.
  - `ILanguageScoped` — спільний контракт `LanguageCode TargetLanguage` для всіх мовозалежних сутностей (R1).
  - `ValueObject` (`readonly record struct` / `record`) — типізовані значення з валідацією інваріантів: `Email`, `Slug`, `LanguageCode`, `Level(Scale, Code)`, `Money(Amount, Currency)`.
- **Багаті доменні моделі (Rich Domain Model, без анемічних сутностей):** приватні сеттери (`private set`), фабричні методи (`Course.Create(...)`, `User.Register(...)`), методи поведінки (`course.Publish()`, `session.Rotate(...)`, `user.Block(...)`) із перевіркою інваріантів і поверненням `Result` / `Result<T>` замість кидання винятків для бізнес-помилок.
- **Репозиторії лише для Aggregate Roots:** інтерфейси репозиторіїв (`ICourseRepository`, `IUserRepository`) оголошуються в `Domain`/`Application`, реалізуються в `Infrastructure`. Для складних читань (каталог, дашборд, аналітика) використовується легкий CQRS — окремі `IQuery`-обробники з `AsNoTracking()` та проєкцією в DTO.
- **Domain Events vs Integration Events:** `IDomainEvent` піднімаються всередині агрегатів і обробляються в межах свого модуля; міжмодульні `IIntegrationEvent` (`*.Contracts`) публікуються через Transactional Outbox + Hangfire (ADR-003).

### 3. Правила залежностей (перевіряються `NetArchTest` у CI)

1. **`Domain`** залежить **лише** від стандартної бібліотеки .NET та `BuildingBlocks.Domain` (жодних посилань на EF Core, ASP.NET, Hangfire чи інші модулі).
2. **`Application`** залежить від власного `Domain`, `BuildingBlocks.Application` та проєктів `*.Contracts` інших модулів.
3. **`Infrastructure`** реалізує інтерфейси `Application` і володіє власним `DbContext`.
4. **Заборона перехресних БД-запитів:** модуль `Learning` **ніколи** не інжектить `ContentDbContext` і не робить SQL `JOIN` до таблиць схеми `content`. Зв’язок відбувається лише за ідентифікаторами (`Guid`) і через `LangLab.Content.Contracts` або події інтеграції.
5. **Окремі SQL-схеми та історія міграцій:** кожен `DbContext` використовує власну схему (`identity`, `content`, `learning`, `ai`, `billing`) і власну таблицю міграцій (`__EFMigrationsHistory` у своїй схемі).
6. **Frontend-межі:** `features/*` можуть імпортувати з `core/` та `shared/ui/`, але **не** напряму з іншого `features/*` (спільні елементи виносяться в `shared/`). Оболонки `public`, `student`, `admin` завантажуються ліниво (`loadChildren`).
