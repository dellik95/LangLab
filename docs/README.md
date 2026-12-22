# Документація LangLab

**Мова / Language:** **Українська** | [English](en/README.md)

**LangLab** — мультимовна AI-платформа для вивчення мов (фокус MVP — іспанська `es`, мови інтерфейсу `uk` та `en`), побудована як модульний моноліт на **.NET 11 (C# 15)** + **Angular 22.3 (Tailwind CSS v4, `@ngrx/signals`)** із розгортанням у Azure (`westeurope`) через **Pulumi**.

---

## Навігація за розділами

### 1. Основні технічні посібники
- [Швидкий старт та робота із системою](getting-started.md) — передумови, Pulumi for Docker (`SQL Server`, `Redis`, `Mailpit`, `Piper TTS`), `.env`, `LangLab.Migrator`, `ContentImporter`, запуск API + SPA, тести та troubleshooting.
- [Огляд архітектури та високорівнева схема](architecture/README.md) — системний контекст, 4 ізольовані доменні модулі, шари Clean Architecture та правила `NetArchTest`.
- [Технічний довідник бекенду (.NET 11)](backend.md) — структура 28 проєктів, `BuildingBlocks`, 4 `DbContext`-и та SQL-схеми, middleware/filters конвеєр, карта всіх 36 груп ендпоінтів, AI-шлюз `AgentRunner`, 2-рівневий TTS-кеш, фонові воркери та CLI-інструменти.
- [Технічний довідник фронтенду (Angular 22.3)](frontend.md) — 3 оболонки з per-route lazy loading (75 чанків), конвеєр HTTP-інтерсепторів із 401 silent refresh, `extractApiError`, стори на Signals, дизайн-система Day/Night, PWA та автоматичний офлайн-кеш (`IndexedDB`).
- [Карта функціоналу та реальні скріншоти платформи](features-overview.md) — наскрізний шлях користувача, курси з програмами, інтерактивні підручники, 13 режимів практики, FSRS-5, AI-студія (8 агентів + RAG), адмін-консоль і живі скріншоти інтерфейсу.
- [Безпека, автентифікація, RBAC, Entitlements та GDPR](security-and-auth.md) — JWT + Refresh Family Rotation, `CredentialsVersion`, MFA (TOTP), Google OIDC, захисти периметру, матриця ролей і тарифів, GDPR-експорт і видалення.
- [CI/CD, інфраструктура Azure (Pulumi) та експлуатація](operations-and-ci-cd.md) — GitHub Actions (`ci.yml`, `cd.yml`, `a11y.yml`), Docker multi-stage моноліт, топологія Azure (FinOps free-first), OpenTelemetry, Health Checks та операційні runbooks.
- [Посібник розробника та матриця тестування](development-guide.md) — Git-flow (`feat/*` → `develop` → `main`), стандарти коду .NET 11 та Angular 22, додавання міграцій і повний перелік тестів.

### 2. Архітектурні конвенції
- [ADR-004 · Мультимовні конвенції (R1–R8)](architecture/multi-language-conventions.md) — осі `targetLanguage` / `uiLocale` / `instructionLocale`, реєстр мов, нормалізація тексту та параметризовані AI-промпти.

### 3. Реальні скріншоти інтерфейсу (`screenshots/`)
Усі зображення у [`docs/screenshots/`](screenshots/) зняті безпосередньо з живого застосунку LangLab (`1440×900`):
- **Публічна частина:** [`landing-light.png`](screenshots/landing-light.png), [`landing-dark.png`](screenshots/landing-dark.png), [`login-light.png`](screenshots/login-light.png)
- **Кабінет студента:** [`dashboard-light.png`](screenshots/dashboard-light.png), [`catalog-light.png`](screenshots/catalog-light.png), [`course-detail-light.png`](screenshots/course-detail-light.png), [`lesson-player-light.png`](screenshots/lesson-player-light.png), [`practice-center-light.png`](screenshots/practice-center-light.png), [`ai-tutor-light.png`](screenshots/ai-tutor-light.png)
- **Адмін-консоль:** [`admin-overview-light.png`](screenshots/admin-overview-light.png), [`admin-courses-light.png`](screenshots/admin-courses-light.png)
