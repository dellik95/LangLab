# Contributing to LangLab

## Branching & Pull Request Workflow

1. **Base branch:** All task branches MUST be created from `develop` using the format `feat/<issue-number>-<short-slug>` (or `fix/<issue-number>-<short-slug>`).
2. **One task = one branch:** Never combine unrelated backlog issues in the same branch.
3. **Target branch:** Open Pull Requests into `develop`. Direct pushes to `main` are prohibited; changes promote to `main` exclusively via Pull Request from `develop` once CI, migrations, and acceptance tests are green.

### Recommended GitHub Branch Protection (`main` & `develop`)
- Require a pull request before merging (minimum 1 approval on `main`).
- Require status checks to pass before merging (`backend-build-test`, `frontend-build-test`, `i18n-parity`, `e2e-axe-a11y`).
- Disallow force-pushes and branch deletion.
- Require conversation resolution before merging.

## Engineering Standards

### Backend (.NET 11 + C# 15)
- **Modular Monolith + Vertical Slice Architecture (VSA) + Clean Architecture Principles:** Enforced by `LangLab.ArchitectureTests` (`NetArchTest.Rules`). Each module owns its `Contracts`, `Domain`, `Application` (`Features/<...>/` with co-located `IEndpoint` / Handlers / Validators), `Infrastructure`, and `Tests` projects; `LangLab.Api` acts as a thin Composition Root (`/Host/`) using only `*.Contracts` outside module wiring.
- **C# 15 Native Unions:** Use `Outcome<TValue>`, `CommandOutcome`, and `DomainFailure` unions with exhaustive `switch` expressions instead of legacy Result wrapper boilerplate.
- **No magic strings or magic numbers:** Centralize routes, limits, error codes, field names, schema names, and status identifiers in strongly-typed enums and constant classes.
- **EF Core Migrations:** **ALL** migrations MUST be generated strictly via `dotnet tool run dotnet-ef migrations add ...`. Manual edits to generated migration files or `*ModelSnapshot.cs` are strictly forbidden.
- **Multi-language Rules (R1–R8):** Follow [docs/architecture/multi-language-conventions.md](docs/architecture/multi-language-conventions.md).

### Frontend (Angular 22.3 + Tailwind CSS v4 + CDK + NgRx SignalStore)
- **Modern Angular:** Standalone & OnPush by default (never set `standalone: true` or `ChangeDetectionStrategy.OnPush`), Signals (`signal`, `computed`, `linkedSignal`, `resource`/`httpResource`), Signal Forms (`@angular/forms/signals`), `@Service()`, `inject()`, native control flow (`@if`, `@for`, `@switch`), no `CommonModule`.
- **Reusable UI:** Extract every reusable primitive into `src/app/shared/ui/`. Avoid duplicating markup, styles, or logic.
- **Separate templates:** Use external `.html` templates (`templateUrl`) for complex/page components; reserve inline templates for tiny atomic primitives.
- **Complex queries:** Prefer `HttpClient.query` for structured search/filter/pagination queries alongside standard REST endpoints.
- **Styling:** Use Tailwind CSS v4 utilities and design-system CSS tokens (`src/styles.css`) rather than custom CSS.
- **Localization:** Every user-visible string must exist in both `public/i18n/uk.json` and `public/i18n/en.json` and pass `npm run i18n:check`.

## Definition of Done (DoD)

- [ ] Backend compiles in `Release` with 0 warnings (`dotnet build src/backend/LangLab.slnx -c Release`).
- [ ] All backend unit, contract, architecture, and integration tests pass (`dotnet test src/backend/LangLab.slnx -c Release`).
- [ ] Any schema changes were generated exclusively via `dotnet ef migrations add` and verified idempotently.
- [ ] OpenAPI schema (`/openapi/v1.json`) reflects new or updated endpoints.
- [ ] Frontend builds in production (`npm run build`), passes unit tests (`npm test -- --watch=false`), and passes i18n key parity (`npm run i18n:check`).
- [ ] UI changes pass WCAG 2.1 AA (`@axe-core/playwright`), keyboard navigation, and target-language `lang` markup checks.
- [ ] No secrets, personal connection strings, or PII appear in source code or logs.
