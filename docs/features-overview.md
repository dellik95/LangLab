# Карта функціоналу та реальні скріншоти LangLab

**Мова / Language:** **Українська** | [English](en/features-overview.md)

Цей документ узагальнює всі функціональні можливості **LangLab**, показує наскрізний шлях користувача й містить реальні скріншоти актуального інтерфейсу (`1440×900`).

---

## 1. Наскрізний шлях користувача (User Journey)

```mermaid
flowchart LR
    Guest["Гість\nЛендинг (/) · Мовне демо (/learn/es)\nПублічний каталог (/courses)"]
    Auth["Реєстрація / Вхід\nEmail+Пароль · Google OIDC · MFA"]
    Onb["Онбординг (/app/onboarding)\nМета · Темп · Placement-тест"]
    Dash["Кабінет студента (/app)\nАктивний курс · План дня · Streak · XP"]
    Learn["Уроки-підручники (/app/lessons/:id)\nБлоки · Аудіо TTS · Tap-to-Translate"]
    Practice["Практика & Словник\n13 режимів вправ · Помилки · FSRS-5"]
    AI["AI-студія (Pro/Ultra/Team)\nТьютор · Перекладач · Діалоги · Письмо · Вимова"]
    Social["Мотивація & Спільнота\nДосягнення · Ліги · Команди"]

    Guest --> Auth --> Onb --> Dash
    Dash --> Learn --> Practice --> Dash
    Dash --> AI --> Practice
    Practice --> Social
```

---

## 2. Публічна частина, теми Day/Night та вхід

| Фіча | Маршрут | Опис |
|---|---|---|
| **Лендинг** | `/` | Тепла іспанська вітрина з адаптивними ілюстраціями Day/Night (сонячний день у світлій темі, зоряна ніч у темній) |
| **Мовне демо** | `/learn/:languageSlug` | Демо-урок без реєстрації + гостьовий контекстний перекладач із rate limiting |
| **Публічний каталог** | `/courses`, `/courses/:slug` | Огляд опублікованих курсів із фільтрами за рівнем і **програмою** (`Course.Program`) |
| **Автентифікація** | `/auth/login`, `/auth/register` | Повноекранний Day/Night спліт-екран, Email+пароль, Google OIDC, MFA (TOTP) |
| **Тарифи та білінг** | `/pricing`, `/pricing/success`, `/pricing/cancel` | `Free`, `Pro` та `Ultra` (місячна/річна оплата), `Team` (ціна за домовленістю), ПДВ ЄС, PDF-рахунки, Stripe Checkout |

### Публічний лендинг (Світла і Темна теми)
![Лендинг LangLab — світла тема](screenshots/landing-light.png)
![Лендинг LangLab — темна тема](screenshots/landing-dark.png)

### Сторінка входу
![Сторінка входу LangLab](screenshots/login-light.png)

---

## 3. Кабінет студента та навчальний цикл (`Content` модуль)

### 3.1. Кабінет студента (`/app`)
Продовження активного курсу, завдання на сьогодні з AI-плану навчання (`/app/ai/study-plan`), XP, серія днів, тижнева активність і швидкі переходи.

![Кабінет студента LangLab](screenshots/dashboard-light.png)

### 3.2. Каталог курсів із Програмами та автоматичним Offline (`/app/courses`)
- **Кілька програм на одному рівні (`Course.Program`):** наприклад *«Повна базова програма»* (A1), *«Життя та подорожі»* (A2), *«Кар’єра та вільне спілкування»* (B1) — без зайвого акценту на CEFR.
- **Навігація:** клік по картці → `courses/{slug}`; клік по CTA → одразу активний урок (*«Продовжити»*) для розпочатого курсу.
- **Автоматичний Offline (PWA):** для Pro/Ultra/Team підписників курси кешуються й оновлюються в `IndexedDB` автоматично у фоні (відображається лише охайна позначка `Offline`).

![Каталог курсів LangLab](screenshots/catalog-light.png)
![Сторінка курсу з модулями та Offline статусом](screenshots/course-detail-light.png)

### 3.3. Інтерактивний урок-підручник та Tap-to-Translate (`/app/lessons/:id`)
Структурований JSON-підручник v2 (теорія, таблиці відмінювань, діалоги з TTS, callout-поради, флешкартки, квізи, чеклисти, місії) + клік по будь-якому іспанському слову для миттєвого перекладу та збереження в словник FSRS-5.

![Плеєр інтерактивного уроку-підручника](screenshots/lesson-player-light.png)

### 3.4. Центр практики (13 режимів + Робота над помилками, `/app/practice`)
Вибір варіанта, заповнення пропуску (з клавіатурою `á é í ó ú ü ñ ¿ ¡`), правда/хиба, порядок слів, пари, переклад, відмінювання, аудіо-диктант (TTS), читання, пошук помилок, вільне письмо, рольова репліка, усна відповідь + персональний словник FSRS-5 (`/app/vocabulary`), граматична бібліотека (`/app/grammar`), досягнення (`/app/achievements`), ліги (`/app/community`) та команди (`/app/teams`).

![Центр практики LangLab](screenshots/practice-center-light.png)

---

## 4. AI-студія (`Ai` модуль — 8 агентів + RAG)

| Інструмент | Маршрут | Entitlement | Функціональність |
|---|---|---|---|
| **AI-Тьютор** | `/app/ai-tutor` | `ai.tutor` | 4 режими (практика, граматика, розмова, корекція), стрімінг SignalR `/hubs/ai-tutor` + REST fallback, поради, словник |
| **Контекстний перекладач** | `/app/ai/translator` | Автентифікація | Збережені та машинні переклади. AI-генерація з поясненнями потребує `ai.translator` |
| **Генератор вправ** | `/app/ai/generator` | `ai.exercise_generator` | Генерація наборів вправ за темою/рівнем та миттєвий запуск приватної сесії |
| **Рольові діалоги** | `/app/ai/roleplay` | `ai.roleplay` | Сценарні місії (ресторан, аеропорт, лікар, співбесіда) з фідбеком і фінальним оцінюванням |
| **Перевірка письма** | `/app/ai/writing` | `ai.writing_review` | Підсвічування точних помилок у тексті, пояснення правил, покращений варіант |
| **Персональний план** | `/app/ai/study-plan` | `ai.tutor` | Тижневий план під щоденний бюджет часу з інтеграцією на Dashboard |
| **Speaking Coach** | `/app/ai/speaking` | `ai.pronunciation` | Запис аудіо (із текстовим fallback), оцінка вимови та GDPR-видалення аудіо |
| **RAG Knowledge** | `/api/ai/knowledge/*` | Авторизовано | Пошук по базі знань курсів та комбіновані навчальні воркфлоу |

![AI-тьютор LangLab](screenshots/ai-tutor-light.png)

---

## 5. Адмін-консоль (`/admin`)

```mermaid
flowchart TB
    Admin["Адмін-консоль (/admin)\nguard: adminConsoleGuard (Staff Roles)"]

    Overview["Огляд (/admin)\nKPI · 14-денна активність · Розподіл рівнів"]
    Courses["Курси & Конструктор (/admin/courses)\nПрограми · Модулі · Drag&Drop Блоки уроків · Preview"]
    Studio["AI Course Studio (/admin/courses/ai-studio)\nІмпорт PPTX/DOCX/PDF -> AI-генерація структури курсу"]
    Bank["Банк вправ (/admin/exercises) · Медіа (/admin/media)\nКонтент Ops (/admin/content-ops): JSON експорт/імпорт, тікети"]
    Users["Користувачі (/admin/users) · Ролі (/admin/roles)\nСтатуси · Скидання сесій · Scoped RBAC"]
    AiOps["AI Ops (/admin/ai)\nВерсіонування промптів · Playground · Логи · Safety · RAG Reindex"]
    Analytics["Аналітика (/admin/analytics)\nKPI · Дохід · Топ курсів · GDPR-придушення (n < 5)"]
    SysOps["Система (/admin/system) · Налаштування (/admin/settings)\nHealth · Storage · Jobs · Feature Flags · Audit · Billing Refunds"]

    Admin --> Overview
    Admin --> Courses --> Studio
    Admin --> Bank
    Admin --> Users
    Admin --> AiOps
    Admin --> Analytics
    Admin --> SysOps
```

![Огляд платформи в Адмін-консолі](screenshots/admin-overview-light.png)
![Керування курсами та програмами в Адмін-консолі](screenshots/admin-courses-light.png)
