# Технічний довідник фронтенду (Angular 22.3 + Tailwind CSS v4)

**Мова / Language:** **Українська** | [English](en/frontend.md)

Фронтенд **LangLab** знаходиться у [`src/frontend/langlab-web/`](../src/frontend/langlab-web/) і побудований на **Angular 22.3**, **TypeScript 6 (strict)**, **Tailwind CSS v4**, **`@ngrx/signals`**, **`@microsoft/signalr`** та **Vitest 5**.

---

## 1. Структура застосунку

```text
src/frontend/langlab-web/
├── public/
│   ├── i18n/                  # uk.json та en.json (1470 ключів, 100% паритет перевіряється у CI)
│   ├── images/                # Акварельні іспанські ілюстрації: денні (*.jpg) та нічні (*-night.jpg)
│   ├── manifest.webmanifest   # PWA-маніфест
│   └── sw.js                  # Service Worker (app shell, static/i18n cache, offline fallback)
├── scripts/
│   └── check-i18n.mjs         # Перевірка паритету ключів uk.json <-> en.json
└── src/
    ├── styles.css             # CSS-токени (Andalusian Light & Seville Night Dark), elevation, surfaces
    └── app/
        ├── app.config.ts      # Router (withComponentInputBinding), HttpClient interceptors, AppInitializer (SW + session)
        ├── app.routes.ts      # 3 верхньорівневі shell-гілки: '', 'app', 'admin'
        ├── core/              # Стори, API-сервіси, інтерсептори, guards, i18n, theme, offline, speech
        ├── layouts/           # PublicShell, StudentShell, AdminShell + per-route lazy routes
        ├── features/          # Доменні фічі (landing, auth, dashboard, catalog, lesson-player, practice, vocabulary, grammar, progress, achievements, ai, community, teams, pricing, profile, admin)
        └── shared/ui/         # 40+ перевикористовуваних UI-примітивів (ll-button, ll-card, ll-icon, ll-course-card, ll-lesson-handbook, ...)
```

---

## 2. Архітектура оболонок, Guards та Per-Route Lazy Loading

Застосунок поділений на **3 ізольовані оболонки (Shells)**. Усі дочірні сторінки у `public.routes.ts`, `student.routes.ts` та `admin.routes.ts` завантажуються **ліниво через `loadComponent`** (продакшн-збірка розбивається на **75 компактних lazy-чанків**):

```mermaid
flowchart TB
    Root["app.routes.ts"]

    Public["PublicShell (/)\nпублічні сторінки"]
    Student["StudentShell (/app)\nguard: authGuard"]
    Admin["AdminShell (/admin)\nguard: adminConsoleGuard"]

    Root --> Public
    Root --> Student
    Root --> Admin

    Public --> P1["Landing (/) · Catalog (/courses) · CourseDetail (/courses/:slug)"]
    Public --> P2["LanguageDemo (/learn/:slug) · Pricing (/pricing) · Legal (/legal/*)"]
    Public --> P3["Auth (/auth/login, register, oidc-callback, verify, reset)"]

    Student --> S1["Dashboard (/app) · Courses (/app/courses) · LessonPlayer (/app/lessons/:id)"]
    Student --> S2["Practice (/app/practice, mistakes*, session, results) · LearningPath"]
    Student --> S3["Vocabulary (/app/vocabulary) · Grammar · Progress · Achievements · Teams · Community"]
    Student --> S4["AI Studio (*entitlementGuard):\n/app/ai-tutor · /app/ai/translator · generator · roleplay · writing · study-plan · speaking"]

    Admin --> A1["AdminOverviewPage (/admin) · Analytics (/admin/analytics) · SystemOps (/admin/system)"]
    Admin --> A2["Courses (/admin/courses, ai-studio, :id editor, preview) · Exercises · Media · ContentOps"]
    Admin --> A3["Users (/admin/users, :id) · Roles (/admin/roles) · AI Ops (/admin/ai) · Settings (/admin/settings)"]
```

### Особливості навігації каталогу курсів
- **Клік по тілу картки (`<article>` у `UiCourseCard`)** завжди відкриває сторінку курсу (`courses/{slug}` або `/app/courses/{slug}`).
- **Клік по кнопці CTA** зупиняє спливання події (`stopPropagation()`):
  - якщо курс **уже розпочато** — кнопка показує *«Продовжити»* і веде напряму в активний/наступний урок (`/app/lessons/{nextLessonId}`);
  - якщо курс **ще не розпочато** — веде на `courses/{slug}`.

---

## 3. HTTP-інтерсептори та 401 Silent Refresh

Порядок реєстрації у [`app.config.ts`](../src/frontend/langlab-web/src/app/app.config.ts) критично важливий (помилки розгортаються зсередини назовні):

```text
[problemDetailsErrorInterceptor, localeAndAuthInterceptor, idempotencyKeyInterceptor, refreshTokenInterceptor]
```

```mermaid
sequenceDiagram
    participant Comp as Component / Service
    participant ErrInt as 1. problemDetailsErrorInterceptor
    participant AuthInt as 2. localeAndAuthInterceptor
    participant IdemInt as 3. idempotencyKeyInterceptor
    participant RefInt as 4. refreshTokenInterceptor
    participant Api as LangLab.Api

    Comp->>ErrInt: HttpClient.post('/api/ai/translations')
    ErrInt->>AuthInt: Передача запиту
    AuthInt->>AuthInt: Додає Accept-Language, Bearer token\nта префікс API_BASE_URL (якщо заданий)
    AuthInt->>IdemInt: Передача запиту
    IdemInt->>IdemInt: Додає X-Idempotency-Key (UUID) для POST
    IdemInt->>RefInt: Передача запиту
    RefInt->>Api: HTTP POST
    Api-->>RefInt: 401 Unauthorized (access token expired)
    RefInt->>Api: Single-flight POST /api/auth/refresh (HttpOnly cookie)
    alt Refresh успішний
        Api-->>RefInt: Новий accessToken
        RefInt->>Api: Повторний HTTP POST з новим Bearer
        Api-->>Comp: 200 OK
    else Refresh не вдався
        RefInt->>RefInt: Редирект на /auth/login?returnUrl=...
        RefInt-->>ErrInt: Помилка
        ErrInt-->>Comp: Нормалізований ApiError (kind, detail, code, traceId, fieldErrors)
    end
```

### Спільні API-утиліти (`core/api/`)
- **`extractApiError(error, fallback)`** ([`api-error.model.ts`](../src/frontend/langlab-web/src/app/core/api/api-error.model.ts)) — єдиний спосіб витягувати повідомлення помилок із нормалізованого `ApiError`, сирого `HttpErrorResponse` чи `Error`.
- **`toHttpParams(record)`** та **`PagedResult<T>`** ([`http-helpers.ts`](../src/frontend/langlab-web/src/app/core/api/http-helpers.ts)) — уніфікована побудова query-параметрів і типізація пагінованих відповідей.
- **Усі синглтон-сервіси** використовують Angular v22 декоратор `@Service()` та `inject()`.

---

## 4. Управління станом, i18n та дизайн-система Day/Night

### Стан (Signals-first)
- **Локальний стан компонентів:** `signal()`, `computed()`, `linkedSignal()`, `resource()`, `input()`, `output()`, `model()`.
- **Глобальні стори (`@ngrx/signals`):**
  - `SessionStore` — поточний користувач, access token (у пам’яті), ролі, `planCode`, `entitlements`, хелпери `hasEntitlement()`, `hasOfflineAccess()`, `hasPracticeUnlimited()`.
  - `I18nStore` — активна локаль (`uk` / `en`), словник перекладів (1470 ключів), `translate(key, params)` та `TranslatePipe` (`'key' | t`).
  - `LanguageRegistryStore` — активні мови платформи, їхні акценти, спецсимволи (`á, é, í, ó, ú, ü, ñ, ¿, ¡`) та TTS-голоси.
  - `StudentProgressStore` — активні курси, XP, серія (streak), прогрес по курсах та уроках.

### Теми Day/Night (`styles.css` + `ThemeService` + `ThemeImagePipe`)
- **Світла тема (Sunny Andalusian Light):** теплий піщаний фон `#FDF8F1`, теракотовий акцент `#C84B24`, сонячний золотий `#EAB308`, теплі тіні, перевірений контраст WCAG 2.1 AA.
- **Темна тема (Seville Night Dark):** глибокий теплий антрацит `#120F0E`, картки `#1C1715`, підсвічена теракота `#D95A2E`, бурштинові акценти `#FBBF24`.
- **Динамічні ілюстрації за часом доби (`ThemeImagePipe`):** зображення (`/images/auth-tower.jpg`, `/images/hero-spain.jpg`, `/images/onboarding-arch.jpg`, `/images/course-cover-spain.jpg`) автоматично перемикаються на нічні версії (`*-night.jpg`) при активації темної теми.

![Світла тема — Sunny Andalusian Light](screenshots/landing-light.png)
![Темна тема — Seville Night Dark](screenshots/landing-dark.png)

---

## 5. PWA та автоматичний офлайн-режим (`OfflineStorageService`)

Офлайн-доступ інтегровано безпосередньо в основний кабінет для підписників **Pro / Premium / Team** (`mobile.offline`) — без окремого пункту меню та без ручних кнопок *«Зберегти / Оновити / Видалити»*:

```mermaid
flowchart TB
    Load["Відкриття каталогу (/app/courses) або курсу (/app/courses/:slug)"]
    Check{"Користувач Pro+\n(mobile.offline)?"}
    Free["Показати замок 'Offline · Pro'\n(посилання на /pricing)"]
    Online{"Є інтернет\n(isOnline)?"}
    Sync["Фонове авто-кешування (autoSyncCatalogCourses /\nensureCourseAutoCached, TTL 15 хв + дедуплікація)"]
    Prune["Авто-очищення видалених/знятих курсів\nз IndexedDB"]
    IDB[("IndexedDB (langlab-offline-v1)\npackages · cabinet · syncQueue")]
    Badge["Позначка 'Offline' на картці та сторінці курсу"]
    OfflineRead["Читання курсів, модулів, уроків та\nзапис прогресу в syncQueue офлайн"]
    Reconnect["Подія window 'online'\n-> Автоматичний flush syncQueue на сервер"]

    Load --> Check
    Check -->|Ні| Free
    Check -->|Так| Online
    Online -->|Так| Sync --> Prune --> IDB --> Badge
    Online -->|Ні| OfflineRead --> IDB
    IDB -.-> Reconnect
```

---

## 6. Правила якості та очищення ресурсів
- Усі таймери (`setTimeout`/`setInterval`), `IntersectionObserver`, `MediaRecorder`, `SignalR` стріми та `window`/`matchMedia` listener-и очищаються через `DestroyRef.onDestroy` або `ngOnDestroy`.
- Використовується лише нативний Angular control flow (`@if`, `@for`, `@switch`), `[class.*]` / `[style.*]` замість `ngClass`/`ngStyle`, без `CommonModule` та `any`.
