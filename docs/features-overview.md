# Карта функціоналу платформи LangLab

**Мова / Language:** **Українська** | [English](en/features-overview.md)

Цей документ узагальнює всі функціональні можливості **LangLab**, показує як вони пов’язані між собою у користувацьких сценаріях, та веде до детальних специфікацій у [`docs/features/`](features/).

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
    AI["AI-студія (Pro/Team)\nТьютор · Перекладач · Діалоги · Письмо · Вимова"]
    Social["Мотивація & Спільнота\nДосягнення · Ліги · Команди"]

    Guest --> Auth --> Onb --> Dash
    Dash --> Learn --> Practice --> Dash
    Dash --> AI --> Practice
    Practice --> Social
```

---

## 2. Публічна частина та білінг

| Фіча | Маршрут | Опис | Детальна спека |
|---|---|---|---|
| **Лендинг** | `/` | Тепла іспанська вітрина з адаптивними ілюстраціями Day/Night, прев’ю платформи, швидким стартом | [landing-and-demo.md](features/public/landing-and-demo.md) |
| **Мовне демо** | `/learn/:languageSlug` | Демо-урок без реєстрації + гостьовий контекстний перекладач (захищений rate-limit) | [landing-and-demo.md](features/public/landing-and-demo.md) |
| **Публічний каталог** | `/courses`, `/courses/:slug` | Огляд опублікованих курсів із фільтром за рівнем і **програмою** (`Course.Program`), відкритий прев’ю-урок | [catalog-and-enrollment.md](features/learning/catalog-and-enrollment.md) |
| **Тарифи та підписки** | `/pricing`, `/pricing/success`, `/pricing/cancel` | `Free`, `Premium (Pro)`, `Team` (місячна/річна оплата), розрахунок ПДВ ЄС, PDF-рахунки, Stripe / Dev checkout, Customer Portal | [pricing-and-subscriptions.md](features/public/pricing-and-subscriptions.md) |

---

## 3. Навчальний цикл (`Content` модуль)

### 3.1. Курси, Програми та Навчальний шлях
- **Підтримка кількох програм одного рівня (`Course.Program`):** система не обмежує рівень одним курсом — на рівні A1/A2/B1 може бути кілька незалежних програм (наприклад, *«Повна базова програма»*, *«Життя та подорожі»*, *«Кар’єра та вільне спілкування»*, *«Інтенсив»*).
- **Інтуїтивна навігація карток:** клік по картці → огляд курсу (`courses/{slug}`); клік по кнопці CTA → одразу активний урок (*«Продовжити»*) для розпочатого курсу або огляд курсу для нового.
- **Офлайн-доступ (PWA):** для Pro/Team підписників усі опубліковані курси автоматично кешуються й оновлюються в `IndexedDB` у фоні (відображається лише позначка `Offline`).
- Специфікації: [catalog-and-enrollment.md](features/learning/catalog-and-enrollment.md), [mobile-app-and-offline.md](features/mobile/mobile-app-and-offline.md).

### 3.2. Плеєр уроку та інтерактивний підручник (`UiLessonHandbook`)
- Уроки підтримують структурований JSON-формат v2 із блоками: **Теорія**, **Таблиці відмінювань**, **Діалоги з озвученням**, **Картки прикладів**, **Callout-поради**, **Алфавіт/Фонетика**, **Інтерактивні квізи**, **Вправи на заповнення пропусків**, **Чеклисти самоперевірки**, **Медіа** та **Місії**.
- **Tap-to-Translate (`UiInteractiveText` + `UiWordContextMenu`):** клік по будь-якому іспанському слову відкриває контекстний переклад, лему, приклад, озвучення TTS та збереження в особистий словник за 1 клік.
- **Відстеження прогресу:** автоматичне збереження активної секції (`IntersectionObserver`), часу навчання та статусу проходження.
- Специфікація: [lesson-player.md](features/learning/lesson-player.md).

### 3.3. Центр практики, Вправи та Робота над помилками
- **13 режимів вправ:** вибір варіанта, заповнення пропуску (з клавіатурою діакритики `á é í ó ú ü ñ ¿ ¡`), правда/хиба, порядок слів, з’єднання пар, переклад, відмінювання дієслів, диктант (аудіо TTS), читання з розумінням, пошук помилок, вільне письмо, рольова репліка, усна відповідь.
- **Серверна перевірка (`ExerciseGradingService`)** з мовною нормалізацією іспанської діакритики та пунктуації.
- **Робота над помилками (`/app/practice/mistakes`):** автоматичний збір помилкових вправ у персональні мікро-сесії для повторення.
- Специфікація: [exercises-and-practice.md](features/learning/exercises-and-practice.md).

### 3.4. Словник (FSRS-5), Граматика та Placement-тест
- **Особистий словник (`/app/vocabulary`):** збережені `Lexeme` + інтервальні флеш-картки за алгоритмом **FSRS-5** (`Again / Hard / Good / Easy`) + інтерактивна гра на зіставлення пар + нейронне озвучення TTS.
- **Граматична бібліотека (`/app/grammar`):** довідник правил, формул і винятків із миттєвим запуском граматичної практики (`grammar:<slug>`).
- **Вступний Placement-тест:** визначення стартового рівня під час онбордингу.
- Специфікації: [vocabulary-and-srs.md](features/learning/vocabulary-and-srs.md), [grammar-and-placement.md](features/learning/grammar-and-placement.md).

---

## 4. Мотивація, Прогрес та Спільнота

- **Кабінет студента (`/app`):** продовження поточного курсу, завдання на сьогодні з активного AI-плану навчання (`/app/ai/study-plan`), XP, серія днів, швидкі переходи.
- **Прогрес (`/app/progress`):** навички за категоріями, тижнева активність, календар занять, пройдений матеріал.
- **Досягнення (`/app/achievements`):** система бейджів, рівнів та Streak Freeze.
- **Ліги (`/app/community`) та Команди (`/app/teams`):** тижневі рейтинги (з опцією приватності) та навчальні групи для шкіл/компаній.
- Специфікації: [dashboard-and-progress.md](features/motivation/dashboard-and-progress.md), [xp-streaks-and-achievements.md](features/motivation/xp-streaks-and-achievements.md).

---

## 5. AI-студія (`Ai` модуль, 8 спеціалізованих агентів)

| Інструмент | Маршрут | Entitlement | Функціональність |
|---|---|---|---|
| **AI-Тьютор** | `/app/ai-tutor` | `ai.tutor` | Діалоговий викладач (4 режими: практика, граматика, розмова, корекція), стрімінг через SignalR `/hubs/ai-tutor` з REST fallback, поради, словникові картки |
| **Контекстний перекладач** | `/app/ai/translator` | `ai.translator` | Переклад із граматичним розбором, прикладами, альтернативами, історією перекладів та збереженням слів |
| **Генератор вправ** | `/app/ai/generator` | `ai.exercise_generator` | Генерація персональних наборів вправ за темою/рівнем та миттєвий запуск приватної практичної сесії |
| **Рольові діалоги** | `/app/ai/roleplay` | `ai.roleplay` | Сценарні місії (ресторан, аеропорт, лікар, співбесіда) з покроковим фідбеком і фінальним оцінюванням |
| **Перевірка письма** | `/app/ai/writing` | `ai.writing_review` | Підсвічування точних фрагментів помилок у тексті, пояснення правил, покращена версія, оцінка |
| **Персональний план** | `/app/ai/study-plan` | `ai.tutor` | Генерація тижневого навчального плану під щоденний бюджет часу, прийняття та відмітка виконаних пунктів на Dashboard |
| **Speaking Coach** | `/app/ai/speaking` | `ai.pronunciation` | Запис аудіо через `MediaRecorder` (із текстовим fallback, якщо мікрофон заборонено), оцінка вимови, видалення аудіо за GDPR |
| **RAG Knowledge & Workflows** | `/api/ai/knowledge/*` | Захищено | Векторно-лексичний пошук по базі знань курсів та комбінований воркфлоу «поясни і попрактикуй» |

Специфікації: [ai-gateway-and-safety.md](features/ai/ai-gateway-and-safety.md), [ai-translator.md](features/ai/ai-translator.md), [ai-tutor-and-roleplay.md](features/ai/ai-tutor-and-roleplay.md).

---

## 6. Адмін-консоль (`/admin`)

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

Специфікації: [courses-and-builder.md](features/admin/courses-and-builder.md), [users-and-rbac.md](features/admin/users-and-rbac.md), [analytics-and-ai-management.md](features/admin/analytics-and-ai-management.md).
