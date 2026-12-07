# ADR-001: Технологічний стек LangLab

**Статус:** Прийнято  
**Пов’язані задачі:** `#9`, `#57`, `#58`, `#59`, `#60`, `#61`, `#64`, `#74`, `#106`, `#110`

## Контекст

Потрібен сучасний, типобезпечний, продуктивний і зручний у підтримці стек для мультимовної навчальної платформи з AI-інструментами, фоновими завданнями, realtime-стрімінгом і суворими вимогами доступності (WCAG 2.1 AA) та GDPR (ЄС).

## Рішення

### 1. Backend (.NET 11)
- **Платформа:** **.NET 11** / **ASP.NET Core 11** (Minimal APIs або тонкі ендпоінти, організовані за вертикальними фічами в межах модулів).
- **ORM та БД:** **EF Core 11** + **SQL Server** (окремий `DbContext` і окрема SQL-схема для кожного модуля; міграції виконуються окремим кроком CI/CD, не при старті HTTP-процесу).
- **Фонові завдання:** **Hangfire** (зберігання стану в схемі `hangfire` SQL Server) для:
  - обробки `OutboxMessage` (доставка листів активації, скидання пароля, нагадувань);
  - періодичного очищення персональних даних за GDPR (`#117` retention purge jobs);
  - асинхронного експорту/видалення даних (`#96`);
  - пакетного імпорту/експорту (`#20`, `#86`), генерації TTS (`#119`) та планових AI-eval прогонів (`#116`).
  - Доступ до Hangfire Dashboard обмежено політикою `Administrator`.
- **Realtime:** **ASP.NET Core SignalR** для:
  - стрімінгу відповідей AI-викладача й рольових діалогів (`#40`, `#88`) по токенах із мінімальною затримкою;
  - оновлення чекліста 3 цілей у живих місіях (`#88`) у реальному часі;
  - миттєвих оновлень XP, серії, досягнень та сповіщень (`#32`, `#33`, `#52`).
- **Валідація та контракти:** **FluentValidation** + стандартний **RFC 7807 `ProblemDetails`** із `traceId` та картою помилок за полями; вбудований **OpenAPI** (`Microsoft.AspNetCore.OpenApi`).
- **AI-оркестрація:** **Microsoft Agent Framework** поверх Azure OpenAI / Azure AI Content Safety / Azure Speech (розгорнутих у **регіоні ЄС**).

### 2. Frontend (Angular 22.3)
- **Фреймворк:** **Angular 22.3** — standalone-компоненти за замовчуванням, `OnPush` за замовчуванням, `signals` / `computed()` / `linkedSignal()`, `input()` / `output()` / `model()`, `inject()`, `@Service`, **Signal Forms** (`@angular/forms/signals`), нативний control flow (`@if`, `@for`, `@switch`), без `CommonModule`.
- **Стилізація та UI-примітиви (без Angular Material):** **Tailwind CSS v4** (з CSS-змінними дизайн-системи `light`/`dark` та динамічним акцентом цільової мови) + **Angular CDK** (`@angular/cdk/a11y`, `overlay`, `dialog`, `listbox`, `drag-drop`) для повної клавіатурної доступності й focus-trap без прив’язки до Material Design.
- **Локалізація UI (`uk` + `en` у MVP):** **Transloco** (або власний signal-based i18n-сервіс) із runtime-перемиканням та CI-перевіркою повноти ключів (`#106`).
- **Типізований API-клієнт:** автогенерація TypeScript DTO/клієнтів з OpenAPI (`openapi-typescript` / `orval`) + `@microsoft/signalr` для realtime-хабів.

### 3. Додаткові інженерні інструменти (рекомендовано)
- **Кешування:** **.NET `HybridCache`** (L1 in-memory + L2 Redis на staging/production) для реєстру мов, опублікованого каталогу курсів, метаданих TTS, а також як backplane для SignalR і сховище Rate Limiter при горизонтальному масштабуванні.
- **Спостережуваність:** **OpenTelemetry** (traces, metrics, structured logs із `traceId`) → локально Aspire Dashboard / Seq, у хмарі Azure Monitor / Application Insights (`#92`).
- **Архітектурні тести:** **NetArchTest.Rules** для автоматичної перевірки меж шарів і модулів у CI.
- **Тестування:** xUnit + Testcontainers (реальний SQL Server в інтеграційних тестах) на бекенді; Vitest/Angular Testing на фронтенді; **Playwright + `@axe-core/playwright`** для E2E та автоматичного гейту WCAG 2.1 AA (`#110`).
- **Інфраструктура:** **Pulumi (Azure Native)** + GitHub Actions з OIDC (`#80`–`#82`, `#91`).

## Наслідки та компроміси

- Відмова від Angular Material на користь **Tailwind CSS v4 + Angular CDK** дає 100% контроль над фірмовим стилем LangLab (м’які картки, градієнти, темний сайдбар адмінки, темна тема студента) і менший бандл, але потребує дисципліни в тестуванні доступності (`#74`, `#110`).
- Hangfire на SQL Server у MVP уникає зайвого брокера повідомлень (RabbitMQ/Service Bus), залишаючи простий деплой і гарантовану доставку через Transactional Outbox.
