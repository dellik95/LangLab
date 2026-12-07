# Developer Guide: Standards, Conventions & Testing

**Language / Мова:** [Українська](../development-guide.md) | **English**

This guide establishes the engineering conventions for contributing to **LangLab** across backend, frontend, documentation, and CI/CD.

---

## 1. Git Workflow (Branching & Release Flow)

```mermaid
flowchart LR
    Dev["develop (integration branch)\n-> auto-deploys CD to Azure Dev"]
    Feat["feat/* · fix/* · refactor/* · docs/*"]
    PR1["PR -> develop\n(Requires green CI:\nBackend + Frontend + Docker)"]
    PR2["Release PR: develop -> main"]
    Main["main (stable release branch)"]

    Dev --> Feat --> PR1 -->|Squash & delete branch| Dev
    PR2 -->|Merge| Main
```

- Never commit directly to `develop` or `main` — open a PR and verify green CI first.
- Keep documentation bilingual (**Ukrainian** in `docs/` and **English** in `docs/en/`).

---

## 2. Backend Standards (.NET 11 / C# 15)

1. **Strict Module Isolation:** modules may reference another module **only** via its `*.Contracts` project. Keep [`ModularMonolithArchitectureTests.cs`](../../tests/architecture/LangLab.ArchitectureTests/ModularMonolithArchitectureTests.cs) updated for every module.
2. **Zero Warnings Policy:** Release builds enforce warnings as errors (`0 Warning(s), 0 Error(s)`).
3. **EF Core & Persistence:**
   - Register every `DbContext` with `LangLabDbContextExtensions.ResolveConnectionString()` + `.AddLangLabInterceptors(sp)`.
   - Use `.AsNoTracking()` on read queries, `.AsSplitQuery()` on multi-`Include` queries (or lightweight `.Select(...)` projections), and `IClock.UtcNow` instead of `DateTimeOffset.UtcNow`.
   - Never embed unbounded user search strings into `HybridCache` keys.
4. **Minimal APIs:**
   - Use `.RequireAuthorization(...).RequireAuthenticatedUser()` with `httpContext.GetRequiredUserId()` instead of repeating manual `UserId` checks.
   - Gate paid routes with `.RequireEntitlement(EntitlementKeys.*)`.
   - Return errors via `Outcome<T>` → `outcome.ToHttpResult(httpContext, ...)` (RFC 7807 `ProblemDetails` + `ApiOutcomeMapper.ResolveTraceId(httpContext)`).
   - Accept `CancellationToken ct` on every async endpoint.
5. **Shared Utilities:** use `LanguageNormalization.Normalize()`, `HashingHelpers.Sha256Hex()`, and `LangLabJsonOptions.Web` from `BuildingBlocks.Domain`.

### Adding an EF Core Migration (Example: `Content` Module)

```powershell
dotnet ef migrations add YourMigrationName `
  --project src/backend/Modules/Content/LangLab.Content.Infrastructure `
  --startup-project src/backend/LangLab.Api `
  --context ContentDbContext `
  --output-dir Persistence/Migrations

dotnet run --project src/backend/tools/LangLab.Migrator/LangLab.Migrator.csproj
```

---

## 3. Frontend Standards (Angular 22.3 + Tailwind CSS v4)

1. **Modern Angular v22:**
   - Standalone components and `OnPush` are defaults (**omit** `standalone: true` and `ChangeDetectionStrategy.OnPush`).
   - Use `@Service()` (not `@Injectable({ providedIn: 'root' })`) and `inject()`.
   - Use `input()`, `output()`, `model()`, `signal()`, `computed()`, `linkedSignal()`, `resource()`, native control flow (`@if`, `@for`, `@switch`), and `[class.*]` / `[style.*]` bindings (zero `CommonModule`, `ngClass`, `ngStyle`, or `any`).
   - All shell child routes must use per-route `loadComponent: () => import(...)`.
2. **HTTP & Errors:**
   - Call relative `/api/...` paths (`localeAndAuthInterceptor` prefixes `API_BASE_URL` automatically).
   - Always extract error text via `extractApiError(err, fallback)` from [`api-error.model.ts`](../../src/frontend/langlab-web/src/app/core/api/api-error.model.ts).
   - Use `toHttpParams()` and `PagedResult<T>` from [`http-helpers.ts`](../../src/frontend/langlab-web/src/app/core/api/http-helpers.ts).
3. **Design, Themes & WCAG 2.1 AA:**
   - Use CSS tokens from [`styles.css`](../../src/frontend/langlab-web/src/styles.css) and vector `<ll-icon>` (no purple/indigo leftovers or raw emojis).
   - Tag target-language content with `lang="es"` or `<ll-target-text>`.
   - Pair Day/Night artwork (`name.jpg` + `name-night.jpg`) with the `| themeImg` pipe.
4. **Localization (i18n):** add every key to **both** `public/i18n/uk.json` and `public/i18n/en.json` and pass `npm run i18n:check`.
5. **Cleanup:** always clear timers, `IntersectionObserver`, `MediaRecorder`, and `window` listeners in `DestroyRef.onDestroy` / `ngOnDestroy`.

---

## 4. Testing Matrix

| Layer | Project / Tool | Command | Current Coverage |
|---|---|---|---|
| **Architecture** | `LangLab.ArchitectureTests` (`NetArchTest`) | `dotnet test tests/architecture/LangLab.ArchitectureTests` | 7 tests (layer rules + 4-module isolation) |
| **Backend Unit / Domain / App** | `Identity.Tests`, `Content.Tests`, `Ai.Tests`, `Billing.Tests` | `dotnet test src/backend/LangLab.slnx --configuration Release` | 144 tests (domain, grading, FSRS-5, AI gateway, Stripe replay, MFA, RBAC) |
| **Backend API / Integration** | `LangLab.Api.Tests` | `dotnet test src/backend/LangLab.Api.Tests` | 24 tests (OpenAPI, GDPR privacy, 2-tier TTS cache, contracts) |
| **SQL Migrations** | `LangLab.Migrator` | Executed in `ci.yml` against SQL Server 2022 | Clean schema creation + idempotent admin bootstrap |
| **Frontend Unit (Vitest)** | `src/frontend/langlab-web` | `npx ng test --watch=false` | 26 files / 53 tests (401 refresh interceptor, course cards, offline, AI, SRS, forms, routing) |
| **i18n Parity** | `scripts/check-i18n.mjs` | `npm run i18n:check` | 1470 keys (`uk.json` == `en.json`) |
| **E2E & Accessibility** | `tests/e2e` (`Playwright` + `axe-core`) | `npm run test:a11y` / `npm run test:e2e` | WCAG 2.1 AA in Light & Dark themes, `uk` & `en`, public & `/app` routes |
