# Frontend Technical Reference (Angular 22.3 + Tailwind CSS v4)

**Language / Мова:** [Українська](../frontend.md) | **English**

The **LangLab** web frontend lives in [`src/frontend/langlab-web/`](../../src/frontend/langlab-web/) and is built with **Angular 22.3**, **TypeScript 6 (strict)**, **Tailwind CSS v4**, **`@ngrx/signals`**, **`@microsoft/signalr`**, and **Vitest 5**.

---

## 1. Directory Structure

```text
src/frontend/langlab-web/
├── public/
│   ├── i18n/                  # uk.json & en.json (1470 keys, 100% parity checked in CI)
│   ├── images/                # Watercolor Spanish illustrations: Day (*.jpg) & Night (*-night.jpg)
│   ├── manifest.webmanifest   # PWA manifest
│   └── sw.js                  # Service Worker (app shell, static/i18n cache, offline fallback)
├── scripts/
│   └── check-i18n.mjs         # UK/EN key parity validator
└── src/
    ├── styles.css             # Theme CSS tokens (Andalusian Light & Seville Night Dark), elevation, surfaces
    └── app/
        ├── app.config.ts      # Router (withComponentInputBinding), HttpClient interceptors, AppInitializer (SW + session)
        ├── app.routes.ts      # 3 top-level shell branches: '', 'app', 'admin'
        ├── core/              # Stores, API services, interceptors, guards, i18n, theme, offline, speech
        ├── layouts/           # PublicShell, StudentShell, AdminShell + per-route lazy routes
        ├── features/          # Feature modules (landing, auth, dashboard, catalog, lesson-player, practice, vocabulary, grammar, progress, achievements, ai, community, teams, pricing, profile, admin)
        └── shared/ui/         # 40+ reusable UI primitives (ll-button, ll-card, ll-icon, ll-course-card, ll-lesson-handbook, ...)
```

---

## 2. Shell Architecture, Guards & Per-Route Lazy Loading

The app is organized into **3 isolated shells**. Every child route in `public.routes.ts`, `student.routes.ts`, and `admin.routes.ts` uses **per-route `loadComponent` lazy loading** (splitting the production bundle into **75 compact lazy chunks**):

```mermaid
flowchart TB
    Root["app.routes.ts"]

    Public["PublicShell (/)\npublic pages"]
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

### Course Card Click vs CTA Routing
- **Clicking anywhere on a course card (`<article>` in `UiCourseCard`)** navigates to `courses/{slug}` (or `/app/courses/{slug}`).
- **Clicking the CTA button** stops propagation (`stopPropagation()`):
  - if the course is **already started**, the CTA displays *"Продовжити / Continue"* and jumps directly into the active/next lesson (`/app/lessons/{nextLessonId}`);
  - if **not started**, it navigates to `courses/{slug}`.

---

## 3. HTTP Interceptor Pipeline & 401 Silent Refresh

Interceptor order in [`app.config.ts`](../../src/frontend/langlab-web/src/app/app.config.ts) is critical (errors unwind inner-to-outer):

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
    ErrInt->>AuthInt: Forward request
    AuthInt->>AuthInt: Sets Accept-Language, Bearer token,\nand prefixes API_BASE_URL (when configured)
    AuthInt->>IdemInt: Forward request
    IdemInt->>IdemInt: Attaches X-Idempotency-Key (UUID) on POST
    IdemInt->>RefInt: Forward request
    RefInt->>Api: HTTP POST
    Api-->>RefInt: 401 Unauthorized (access token expired)
    RefInt->>Api: Single-flight POST /api/auth/refresh (HttpOnly cookie)
    alt Refresh succeeds
        Api-->>RefInt: New accessToken
        RefInt->>Api: Retry HTTP POST with new Bearer token
        Api-->>Comp: 200 OK
    else Refresh fails
        RefInt->>RefInt: Redirect to /auth/login?returnUrl=...
        RefInt-->>ErrInt: Error
        ErrInt-->>Comp: Normalized ApiError (kind, detail, code, traceId, fieldErrors)
    end
```

### Shared API Utilities (`core/api/`)
- **`extractApiError(error, fallback)`** ([`api-error.model.ts`](../../src/frontend/langlab-web/src/app/core/api/api-error.model.ts)) — canonical error message extractor supporting normalized `ApiError`, raw `HttpErrorResponse`, and `Error`.
- **`toHttpParams(record)`** & **`PagedResult<T>`** ([`http-helpers.ts`](../../src/frontend/langlab-web/src/app/core/api/http-helpers.ts)) — shared query-parameter builder and generic pagination DTO.
- **All singleton services** use Angular v22 `@Service()` and `inject()`.

---

## 4. State Management, i18n & Day/Night Design System

- **Reactive State:** `signal()`, `computed()`, `linkedSignal()`, `resource()`, `input()`, `output()`, `model()`, plus `@ngrx/signals` global stores (`SessionStore`, `I18nStore`, `LanguageRegistryStore`, `StudentProgressStore`).
- **Day/Night Themes (`styles.css` + `ThemeService` + `ThemeImagePipe`):**
  - **Sunny Andalusian Light:** warm sand canvas `#FDF8F1`, terracotta primary `#C84B24`, golden accent `#EAB308`, WCAG 2.1 AA contrast verified.
  - **Seville Night Dark:** warm obsidian `#120F0E`, card surface `#1C1715`, illuminated terracotta `#D95A2E`, amber `#FBBF24`.
  - **Time-of-day Artwork (`ThemeImagePipe`):** automatically swaps watercolor illustrations between Day (`*.jpg`) and Night (`*-night.jpg`) variants when switching themes.

![Light Theme — Sunny Andalusian Light](../screenshots/landing-light.png)
![Dark Theme — Seville Night Dark](../screenshots/landing-dark.png)

---

## 5. PWA & Automatic Offline Mode (`OfflineStorageService`)

Offline courses are embedded directly inside the main student cabinet for **Pro / Premium / Team** (`mobile.offline`) subscribers with zero manual cache buttons:

```mermaid
flowchart TB
    Load["Open Catalog (/app/courses) or Course Detail (/app/courses/:slug)"]
    Check{"User has Pro+\n(mobile.offline)?"}
    Free["Show 'Offline · Pro' lock badge\n(links to /pricing)"]
    Online{"Online\n(isOnline)?"}
    Sync["Background auto-cache (autoSyncCatalogCourses /\nensureCourseAutoCached, 15m TTL + in-flight dedupe)"]
    Prune["Auto-prune unpublished/removed courses\nfrom IndexedDB"]
    IDB[("IndexedDB (langlab-offline-v1)\npackages · cabinet · syncQueue")]
    Badge["Display clean 'Offline' badge"]
    OfflineRead["Read courses, modules, lessons & queue\nprogress mutations offline"]
    Reconnect["window 'online' event\n-> Auto-flush syncQueue to API"]

    Load --> Check
    Check -->|No| Free
    Check -->|Yes| Online
    Online -->|Yes| Sync --> Prune --> IDB --> Badge
    Online -->|No| OfflineRead --> IDB
    IDB -.-> Reconnect
```
