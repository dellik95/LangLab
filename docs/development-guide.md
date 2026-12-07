# Посібник розробника: стандарти, розширення та тестування

**Мова / Language:** **Українська** | [English](en/development-guide.md)

Цей документ фіксує інженерні стандарти **LangLab**, яких має дотримуватися кожна зміна в бекенді, фронтенді та інфраструктурі.

---

## 1. Git-процес (Branching & Release Flow)

```mermaid
flowchart LR
    Dev["develop (інтеграційна гілка)\n-> авто-деплой CD у Azure Dev"]
    Feat["feat/* · fix/* · refactor/* · docs/*"]
    PR1["PR -> develop\n(Обов'язково зелений CI:\nBackend + Frontend + Docker)"]
    PR2["Release PR: develop -> main"]
    Main["main (стабільна релізна гілка)"]

    Dev --> Feat --> PR1 -->|Squash & delete branch| Dev
    Dev --> PR2 -->|Merge| Main
```

- Не комітьте напряму в `main` або `develop` — усі зміни йдуть через feature/fix/refactor/docs PR.
- Перед мерджем PR переконайтеся, що `CI` (`Backend`, `Frontend`, `Docker image`) пройшов без помилок.

---

## 2. Стандарти розробки бекенду (.NET 11 / C# 15)

1. **Сувора модульна ізоляція:**
   - Модуль може посилатися на інший модуль **лише** через його `*.Contracts` проєкт.
   - Усі нові модулі/збірки мають бути покриті тестами у [`ModularMonolithArchitectureTests.cs`](../tests/architecture/LangLab.ArchitectureTests/ModularMonolithArchitectureTests.cs).
2. **Release-збірка з warnings-as-errors:** код має збиратися з `0 Warning(s), 0 Error(s)`.
3. **EF Core та репозиторії:**
   - Реєструйте `DbContext` через `LangLabDbContextExtensions.ResolveConnectionString()` + `.AddLangLabInterceptors(sp)`.
   - Для read-only запитів завжди додавайте `.AsNoTracking()`.
   - Для запитів із 2+ `.Include(...)` додавайте `.AsSplitQuery()` (щоб уникнути декартового вибуху) або використовуйте легкі SQL-проєкції `.Select(...)`.
   - Не кладіть неконтрольовані користувацькі рядки пошуку в ключі `HybridCache`.
   - Використовуйте `IClock.UtcNow` замість `DateTimeOffset.UtcNow`.
4. **Minimal API ендпоінти:**
   - Для авторизованих груп використовуйте `.RequireAuthorization(...).RequireAuthenticatedUser()` і отримуйте `var userId = httpContext.GetRequiredUserId();`.
   - Для платних фіч додавайте `.RequireEntitlement(EntitlementKeys.*)`.
   - Усі помилки повертайте через `Outcome<T>` → `outcome.ToHttpResult(httpContext, ...)` (RFC 7807 `ProblemDetails` із `ApiOutcomeMapper.ResolveTraceId(httpContext)`).
   - Усі асинхронні маршрути мають приймати `CancellationToken ct`.
5. **Спільні утиліти:** використовуйте `LanguageNormalization.Normalize()`, `HashingHelpers.Sha256Hex()`, `LangLabJsonOptions.Web` замість локальних копій.

### Як додати EF Core міграцію (приклад для модуля `Content`)

```powershell
dotnet ef migrations add YourMigrationName `
  --project src/backend/Modules/Content/LangLab.Content.Infrastructure `
  --startup-project src/backend/LangLab.Api `
  --context ContentDbContext `
  --output-dir Persistence/Migrations

# Перевірити застосування локально
dotnet run --project src/backend/tools/LangLab.Migrator/LangLab.Migrator.csproj
```

---

## 3. Стандарти розробки фронтенду (Angular 22.3 + Tailwind CSS v4)

1. **Сучасний Angular v22:**
   - Standalone-компоненти за замовчуванням (**не пишіть** `standalone: true` і `changeDetection: ChangeDetectionStrategy.OnPush`).
   - Для синглтон-сервісів використовуйте `@Service()` (не `@Injectable({ providedIn: 'root' })`) та `inject()`.
   - Використовуйте `input()`, `output()`, `model()`, `signal()`, `computed()`, `linkedSignal()`, `resource()`.
   - Нативний control flow (`@if`, `@for`, `@switch`), `[class.*]` / `[style.*]` — **жодних** `CommonModule`, `ngClass`, `ngStyle`, `*ngIf`, `any`.
   - Усі маршрути у `public.routes.ts`, `student.routes.ts`, `admin.routes.ts` — виключно через `loadComponent: () => import(...)`.
2. **Робота з HTTP та помилками:**
   - Використовуйте відносні `/api/...` шляхи (інтерсептор `localeAndAuthInterceptor` сам додасть `API_BASE_URL`).
   - Для витягування тексту помилки завжди використовуйте `extractApiError(err, fallback)` із [`api-error.model.ts`](../src/frontend/langlab-web/src/app/core/api/api-error.model.ts).
   - Для query-параметрів і пагінації використовуйте `toHttpParams()` та `PagedResult<T>` із [`http-helpers.ts`](../src/frontend/langlab-web/src/app/core/api/http-helpers.ts).
3. **Дизайн, теми та доступність (WCAG 2.1 AA):**
   - Використовуйте CSS-токени з [`styles.css`](../src/frontend/langlab-web/src/styles.css) (ніяких хардкоджених фіолетових/індиго градієнтів чи сирих Unicode-емодзі замість `<ll-icon>`).
   - Для іспанського контенту проставляйте `lang="es"` або використовуйте `<ll-target-text>`.
   - Для адаптивних ілюстрацій Day/Night додавайте пару `name.jpg` + `name-night.jpg` у `public/images/` і застосовуйте пайп `| themeImg`.
4. **Локалізація (i18n):**
   - Кожен новий ключ додається **одночасно** у `public/i18n/uk.json` та `public/i18n/en.json`.
   - Перевірка паритету: `npm run i18n:check`.
5. **Очищення ресурсів:**
   - Кожен `setTimeout`, `setInterval`, `IntersectionObserver`, `MediaRecorder` або `window.addEventListener` обов’язково очищається через `DestroyRef.onDestroy` / `ngOnDestroy`.

---

## 4. Матриця тестування

| Рівень | Проєкт / Інструмент | Команда | Поточне покриття |
|---|---|---|---|
| **Архітектура** | `LangLab.ArchitectureTests` (`NetArchTest`) | `dotnet test tests/architecture/LangLab.ArchitectureTests` | 7 тестів (шари + ізоляція всіх 4 модулів) |
| **Бекенд Unit / Domain / App** | `Identity.Tests`, `Content.Tests`, `Ai.Tests`, `Billing.Tests` | `dotnet test src/backend/LangLab.slnx --configuration Release` | 144 тести (домен, грейдинг, FSRS-5, AI-шлюз, Stripe HMAC/replay, MFA, RBAC) |
| **Бекенд API / Integration** | `LangLab.Api.Tests` | `dotnet test src/backend/LangLab.Api.Tests` | 24 тести (OpenAPI, Privacy/GDPR, TTS 2-tier cache, Auth/Contracts) |
| **Міграції SQL Server** | `LangLab.Migrator` + `MigrationsIntegrationTests` | Виконується у `ci.yml` проти SQL Server 2022 | Перевірка чистого застосування міграцій і bootstrap admin |
| **Фронтенд Unit (Vitest)** | `src/frontend/langlab-web` | `npx ng test --watch=false` | 26 файлів / 53 тести (інтерсептори 401 refresh, картки, офлайн, AI, словник, форми, роутинг) |
| **i18n паритет** | `scripts/check-i18n.mjs` | `npm run i18n:check` | 1470 ключів (`uk.json` == `en.json`) |
| **E2E & Accessibility** | `tests/e2e` (`Playwright` + `@axe-core/playwright`) | `npm run test:a11y` / `npm run test:e2e` | WCAG 2.1 AA для світлої/темної тем, `uk`/`en`, публічних та `/app` маршрутів |
