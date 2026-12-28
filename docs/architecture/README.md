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

        subgraph Modules["10 ізольованих доменних модулів (окремі DbContext та SQL-схеми)"]
            Identity["Identity\nschema: identity"]
            Notifications["Notifications\nschema: notifications"]
            Content["Content\nschema: content"]
            Placement["Placement\nschema: placement"]
            Speech["Speech\nschema: speech"]
            Community["Community\nschema: community"]
            Ai["Ai\nschema: ai"]
            Knowledge["Knowledge\nschema: knowledge"]
            Translation["Translation\nschema: translation"]
            Billing["Billing\nschema: billing"]
        end
    end

    SQL[("Azure SQL / SQL Server 2025\nEF Core 11 (10 схем)")]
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

## 2. Структура шарів і Vertical Slices усередині кожного модуля

Кожен із 10 модулів (`Identity`, `Notifications`, `Content`, `Placement`, `Speech`, `Community`, `Ai`, `Knowledge`, `Translation`, `Billing`) має власну Solution Folder у `LangLab.slnx` і поділений на 4 виробничі проєкти + тестовий проєкт, а всередині `*.Application` функціональність організована за **Vertical Slice Architecture** (`Features/<SubArea>/<UseCase>/` із ко-локованими `Handler`, `Validator`, `Response` та Minimal API `IEndpoint`):

```mermaid
flowchart BT
    Domain["*.Domain\nСутності, Value Objects, Enums, Інваріанти\n(0 залежностей від EF Core / ASP.NET)"]
    Contracts["*.Contracts\nПублічні інтерфейси та DTO\nдля міжмодульної взаємодії"]
    App["*.Application (Vertical Slices)\nFeatures/*/ — Commands, Queries, Handlers,\nValidators, Co-located Minimal API IEndpoint"]
    Infra["*.Infrastructure\nDbContext, Сфокусовані стори, Зовнішні провайдери,\nEF Migrations, Background Workers, Health Probes"]
    Host["Host (LangLab.Api)\nТонкий Composition Root: Add*Module / Map*Module,\nMiddleware, Cross-Module Read Aggregators (через Contracts)"]

    App --> Domain
    App --> Contracts
    Infra --> App
    Infra --> Domain
    Infra --> Contracts
    Host --> Infra
    Host --> Contracts
```

<a id="module-boundaries"></a>
### Межі модулів і відповідальність за дані

[Архітектурні тести](../../tests/architecture/LangLab.ArchitectureTests) перевіряють посилання між збірками, ко-локацію `IEndpoint` у `Features.*`, ізоляцію Host (`LangLab.Api` не звертається до внутрішніх шарів модулів поза `Program`/`ApiPipeline`) і власників схем EF. `Domain` і `Contracts` не залежать від `Application`, `Infrastructure` чи ASP.NET Core. `Application` не має залежності від EF Core та отримує доступ до сховища через інтерфейси свого модуля. Інші модулі використовують виключно публічні `*.Contracts` власника.

| Модуль | Відповідальність | Межа взаємодії |
|---|---|---|
| Identity | Облікові записи, навчальні налаштування, права та запити на видалення | Надає контекст через `IUserLearningContextReader`, `ICommunityProfileReader` та `INotificationRecipientReader`. Під час видалення кожен модуль зберігає власну квитанцію. |
| Notifications | Нагадування про навчання, налаштування тихих годин, push-підписки та Outbox доставки нагадувань | Читає активних отримувачів через `INotificationRecipientReader` (`Identity.Contracts`) і надсилає пошту через `IEmailSender` (`BuildingBlocks.Application`). |
| Content | Каталог курсів, публікація, прогрес, навчальні сесії, словник (FSRS-5), граматика й гейміфікація | Передає опубліковані матеріали й метрики через `Content.Contracts` (`ISpeechSourceCatalogReader`, `ILearningMetricsReader`). Озвучення викликає через `ISpeechSynthesizer`, переклад лексеми — через `IContextualTranslator`. |
| Placement | Адаптивне CEFR-тестування рівня (onboarding placement) та банк питань | Споживає `IPlacementAssessor` (`Placement.Contracts`), реалізований AI-модулем, та читає мови через `ILanguageRegistryReader`. |
| Speech | Синтез мовлення (Piper / Azure Speech), контент-адресований кеш аудіо й прогрів озвучення | Читає джерела озвучення через `ISpeechSourceCatalogReader` (`Content.Contracts`), надає `ISpeechSynthesizer` у `Speech.Contracts`. |
| Community | Команди, запрошення, призначення курсів, рейтинги та групові челенджі | Читає профілі через `ICommunityProfileReader` (`Identity.Contracts`) і навчальні метрики через `ILearningMetricsReader` (`Content.Contracts`). |
| Ai | Шлюз LLM-агентів, квоти/резерви, діалоги, генератор вправ, рольові ігри, письмо, план навчання та вимова | Надає `IAiTranslatorAgent`, `IAiContentModerator`, `AiChatStatus` та `AiEmbeddingSettings` через `Ai.Contracts`; споживає `IKnowledgeRetriever` і `ITranslationUsageReader`. |
| Knowledge | RAG-індексація контенту, векторний та повнотекстовий пошук по чанках уроків | Читає уроки через `ILessonIndexSource` (`Content.Contracts`), надає `IKnowledgeRetriever`, `IKnowledgeIndexSynchronizer`, `IKnowledgeStatsReader`. |
| Translation | Контекстні та NMT-переклади (Azure / Google / AI), маршрутизація, кеш, політики та аудит перекладів | Надає `IContextualTranslator`, `ITranslationOperations`, `ITranslationUsageReader`; викликає LLM-перекладача через `IAiTranslatorAgent` (`Ai.Contracts`). Аудит перекладу зберігається разом зі зміною через Outbox. |
| Billing | Угоди, фінансові документи і розрахунок тарифу | Billing фіксує зміну тарифу й Outbox разом. Identity застосовує редакцію через `IUserBillingPlanSync` і підтверджує її в Inbox. |

При конфлікті версії повторно читайте стан у модулі-власнику. Для звірки між схемами використовуйте [діагностику й відновлення](../../src/backend/diagnostics/README.md).

---

## 3. Ключові архітектурні рішення

- **Один контейнер для API + SPA:** у продакшені Angular 22 збирається у `wwwroot/` контейнера `LangLab.Api`. Це прибирає CORS-складність, окремий Nginx-контейнер та подвійний деплой.
- **Спільні `BuildingBlocks`:** базові примітиви `Entity<TId>`, `Outcome<T>` / `DomainFailure`, `IClock`, `ICurrentUser`, `IEntitlementChecker`, `IEmailSender`, `LanguageNormalization`, `HashingHelpers`, та провайдер-агностичний `LangLabDbContextExtensions.AddLangLabInterceptors()` для єдиного підключення інтерсепторів в усіх 7 `DbContext`.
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
