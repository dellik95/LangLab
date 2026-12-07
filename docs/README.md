# Документація LangLab

**Мова / Language:** **Українська** | [English](en/README.md)

**LangLab** — мультимовна AI-платформа для вивчення мов (фокус MVP — іспанська `es`, мови інтерфейсу `uk` та `en`), побудована як модульний моноліт на **.NET 11 (C# 15)** + **Angular 22.3 (Tailwind CSS v4, `@ngrx/signals`)** із розгортанням у Azure (`westeurope`) через **Pulumi**.

---

## Навігація за розділами

### 1. Основні технічні посібники (Почати тут)
- [Швидкий старт та робота із системою](getting-started.md) — передумови, Docker Compose (`SQL Server`, `Redis`, `Mailpit`, `Piper TTS`), `.env`, `LangLab.Migrator`, `ContentImporter`, запуск API + SPA, тести та troubleshooting.
- [Огляд архітектури та високорівнева схема](architecture/README.md) — системний контекст, 4 ізольовані доменні модулі, шари Clean Architecture та правила `NetArchTest`.
- [Технічний довідник бекенду (.NET 11)](backend.md) — структура 28 проєктів, `BuildingBlocks`, 4 `DbContext`-и та SQL-схеми, middleware/filters конвеєр, карта всіх 36 груп ендпоінтів, AI-шлюз `AgentRunner`, 2-рівневий TTS-кеш, фонові воркери та CLI-інструменти.
- [Технічний довідник фронтенду (Angular 22.3)](frontend.md) — 3 оболонки з per-route lazy loading (75 чанків), конвеєр HTTP-інтерсепторів із 401 silent refresh, `extractApiError`, стори на Signals, дизайн-система Day/Night, PWA та автоматичний офлайн-кеш (`IndexedDB`).
- [Карта функціоналу платформи](features-overview.md) — наскрізний шлях користувача, усі можливості студентського кабінету, AI-студії (8 агентів + RAG), курсів із програмами та адмін-консолі.
- [Безпека, автентифікація, RBAC, Entitlements та GDPR](security-and-auth.md) — JWT + Refresh Family Rotation, `CredentialsVersion`, MFA (TOTP), Google OIDC, CSRF/Rate-Limiting/SSML/Path-Traversal/Stripe Replay захисти, матриця ролей і тарифів, GDPR-експорт і видалення.
- [CI/CD, інфраструктура Azure (Pulumi) та експлуатація](operations-and-ci-cd.md) — GitHub Actions (`ci.yml`, `cd.yml`, `a11y.yml`), Docker multi-stage моноліт, топологія Azure (FinOps free-first), OpenTelemetry, Health Checks та операційні runbooks.
- [Посібник розробника та матриця тестування](development-guide.md) — Git-flow (`feat/*` → `develop` → `main`), стандарти коду .NET 11 та Angular 22, додавання міграцій і повний перелік тестів.

---

### 2. Архітектурні рішення (ADR) та моделі даних (`architecture/`)
- [ADR-001 · Технологічний стек](architecture/adr-001-tech-stack.md)
- [ADR-002 · Модульний моноліт, структура проєктів та межі модулів](architecture/adr-002-modular-monolith.md)
- [ADR-003 · Взаємодія між модулями та SignalR](architecture/adr-003-inter-module-communication.md)
- [ADR-004 · Мультимовні конвенції (R1–R8)](architecture/multi-language-conventions.md)
- [ADR-005 · Кешування (`HybridCache`) та інтерсептори (EF Core & Angular)](architecture/adr-005-caching-and-interceptors.md)
- [Опис доменних і реляційних моделей даних (ER-діаграма та таблиці)](architecture/domain-models.md)

---

### 3. Дизайн-система (`design/`)
- [Дизайн-система та візуальні токени](design/design-system.md) — сонячна світла й нічна темна палітри, типографіка, компоненти та галерея екранів.
- [Дизайн мобільного додатку](design/mobile-app-design.md) — мобільні патерни, нижня навігація та адаптація під Capacitor.

---

### 4. Детальні функціональні специфікації (`features/`)

#### Публічна частина (`features/public/`)
- [Лендинг, мовні сторінки та гостьове демо](features/public/landing-and-demo.md)
- [Тарифи, вибір підписки та ПДВ ЄС](features/public/pricing-and-subscriptions.md)

#### Автентифікація, акаунт та онбординг (`features/auth/`)
- [Вхід за паролем та захист від зловживань](features/auth/login.md)
- [Реєстрація, підтвердження email та GDPR-згоди](features/auth/registration-and-verification.md)
- [Відновлення пароля, сесії та пристрої](features/auth/password-recovery-and-sessions.md)
- [Зовнішній вхід (Google / Microsoft / Apple) та MFA](features/auth/external-auth-and-mfa.md)
- [Онбординг та мовозалежний навчальний профіль](features/auth/onboarding.md)
- [Профіль користувача, налаштування та приватність (GDPR)](features/auth/profile-and-privacy.md)

#### Навчальний цикл (`features/learning/`)
- [Каталог курсів, програми, запис і навчальний шлях](features/learning/catalog-and-enrollment.md)
- [Плеєр уроку та Tap-to-Translate](features/learning/lesson-player.md)
- [Вправи, нормалізація, режим фокусу та робота над помилками](features/learning/exercises-and-practice.md)
- [Особистий словник Lexeme, картки FSRS-5 та TTS](features/learning/vocabulary-and-srs.md)
- [Граматична бібліотека та вступний тест](features/learning/grammar-and-placement.md)

#### Прогрес і мотивація (`features/motivation/`)
- [Кабінет студента, прогрес і навички](features/motivation/dashboard-and-progress.md)
- [XP, серії за мовами, Streak Freeze, досягнення та нагадування](features/motivation/xp-streaks-and-achievements.md)

#### AI-інструменти (`features/ai/`)
- [AI-шлюз, параметризовані промпти, безпека та оцінювання](features/ai/ai-gateway-and-safety.md)
- [Контекстний AI-перекладач](features/ai/ai-translator.md)
- [AI-викладач, рольові місії, письмо та вимова](features/ai/ai-tutor-and-roleplay.md)

#### Адміністрування та контент (`features/admin/`)
- [Курси, модулі, візуальний конструктор та імпорт контенту](features/admin/courses-and-builder.md)
- [Користувачі, bootstrap адміністратора та scoped-ролі](features/admin/users-and-rbac.md)
- [Огляд платформи, аналітика та керування AI-агентами](features/admin/analytics-and-ai-management.md)

#### Мобільний додаток та офлайн (`features/mobile/`)
- [Мобільний додаток (iOS / Android) та автоматичний офлайн-режим](features/mobile/mobile-app-and-offline.md)
