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
    Stripe["Stripe API / Webhooks"]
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

<a id="module-boundaries"></a>
### Межі модулів і відповідальність за дані

[Архітектурні тести](../../tests/architecture/LangLab.ArchitectureTests) перевіряють посилання між збірками, залежності HTTP-обробників і власників схем EF. Domain не залежить від Application, Infrastructure чи API. Application отримує доступ до сховища через інтерфейси свого модуля. Інші модулі використовують публічні контракти власника.

| Модуль | Відповідальність | Межа взаємодії |
|---|---|---|
| Identity | Облікові записи, навчальні налаштування, права та запити на видалення | Надає контекст через `IUserLearningContextReader`. Під час видалення кожен модуль зберігає власну квитанцію. |
| Content | Публікація, прогрес, навчальні сесії та озвучення | Передає опубліковані матеріали через Content.Contracts. Власник уроку перевіряє видимість усього шляху до нього. |
| Ai | Діалоги, резерви, переклади та індекс знань | Аудит перекладу зберігається разом зі зміною. Identity розпізнає повтор за ідентифікатором події. |
| Billing | Угоди, фінансові документи і розрахунок тарифу | Billing фіксує зміну тарифу й Outbox разом. Identity застосовує редакцію через `IUserBillingPlanSync` і підтверджує її в Inbox. |

При конфлікті версії повторно читайте стан у модулі-власнику. Для звірки між схемами використовуйте [діагностику й відновлення](../../src/backend/diagnostics/README.md).

---

## 3. Ключові архітектурні рішення

- **Один контейнер для API + SPA:** у продакшені Angular 22 збирається у `wwwroot/` контейнера `LangLab.Api`. Це прибирає CORS-складність, окремий Nginx-контейнер та подвійний деплой.
- **Спільні `BuildingBlocks`:** базові примітиви `Entity<TId>`, `Outcome<T>` / `DomainFailure`, `IClock`, `ICurrentUser`, `IEntitlementChecker`, `LanguageNormalization`, `HashingHelpers`, та провайдер-агностичний `LangLabDbContextExtensions.AddLangLabInterceptors()` для єдиного підключення інтерсепторів в усіх 4 `DbContext`.
- **Безпека за замовчуванням:** короткоживучий Access JWT (15 хв) + `HttpOnly` Refresh Cookie з ротацією сімейств токенів і `CredentialsVersion`, `OriginCsrfEndpointFilter`, `RequireAuthenticatedUserEndpointFilter`, `RequireEntitlement`, rate limiting із довіреними приватними підмережами проксі.
- **Offline-first PWA для Pro+:** автоматичне фонове кешування опублікованих курсів у `IndexedDB` з TTL-оновленням, очищенням видалених курсів і чергою синхронізації прогресу без ручних кнопок.

---

<a id="plan-policy"></a>
### ADR · Тарифи, квоти та команди

**Прийнято 17 грудня 2026.** Кількість учасників різна, тому вартість Team узгоджується індивідуально. Публічний Checkout доступний для Pro й Ultra. Billing надає каталог, Identity визначає права, AI обліковує споживання окремо для кожного користувача й агента за календарний місяць UTC.

| Тариф | Місяць | Рік | Токенів на платного агента щомісяця |
|---|---:|---:|---:|
| Free | 0 € | 0 € | 0 |
| Pro | 9,99 € | 95,88 € | 100 000 |
| Ultra | 19,99 € | 191,88 € | 300 000 |
| Team | за домовленістю | за домовленістю | 500 000 власнику |

Учасники мають власні квоти. Перехід між тарифами зберігає використання та резерви. Окремо діє грошова межа `Ai:DefaultMonthlySpendCapUsd`. Вступне визначення рівня залишається доступним на Free.

Перший адміністратор під час ініціалізації отримує Pro як ручний доступ без строку дії. Його запис оплати залишається Free до першої зміни від Billing. Повторний запуск зберігає чинні права.

Із чинної підписки та ручного доступу обирається найвищий рівень у порядку Team → Ultra → Pro → Free. Після завершення пільгового періоду без права власника на керування команда переходить у режим читання. Склад, прогрес і завдання зберігаються. Після поновлення знову можна змінювати команду та приймати чинні запрошення.

Міграція `IntroduceProUltraAndQuotedTeam` оновлює каталог. Старий код `premium` читається як Pro. Історичні рахунки, угоди та підписані події зберігають початкові значення. Оновити всі репліки й клієнт разом до продажу Ultra. За наявності записів Ultra зберегти нову схему та виправляти код без відкату каталогу.

## 4. Детальні документи

- [Технічний довідник бекенду](../backend.md) — модулі, БД-схеми, ендпоінти, кешування, TTS, фонові воркери.
- [Технічний довідник фронтенду](../frontend.md) — Angular 22, shells, lazy routing, інтерсептори, дизайн-система, PWA/Offline.
- [Безпека, автентифікація, права доступу та GDPR](../security-and-auth.md) — JWT, MFA, OIDC, RBAC, Entitlements, Stripe.
- [CI/CD, інфраструктура Azure та експлуатація](../operations-and-ci-cd.md) — GitHub Actions, Docker, Pulumi, OpenTelemetry.
- [ADR-004 · Мультимовні конвенції (R1–R8)](multi-language-conventions.md) — `targetLanguage`, `uiLocale`, `instructionLocale`, реєстр мов, нормалізація та AI-промпти.

[Сховище перекладів, провайдери, адміністрування та розгортання](translations.md)

[План розвитку перекладача, маршрутизації, квот та контролю якості](translation-improvement-plan.md)
