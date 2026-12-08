# CI/CD, інфраструктура Azure (Pulumi) та експлуатація

**Мова / Language:** **Українська** | [English](en/operations-and-ci-cd.md)

У цьому документі описано, як **LangLab** збирається, тестується, пакується в Docker-контейнер і розгортається в Azure (регіон ЄС `westeurope`) з мінімальними витратами (FinOps free-first).

---

## 1. GitHub Actions пайплайни (`.github/workflows/`)

| Workflow | Тригер | Що виконує |
|---|---|---|
| **[`ci.yml`](../.github/workflows/ci.yml)** | `push` та `pull_request` у `develop` і `main` | 1) **Backend (.NET 11) + Migrations**: Release-збірка (warnings=errors), 175 тестів (unit/contract/API/NetArchTest), реальний прогін `LangLab.Migrator` проти сервісу SQL Server 2022.<br>2) **Frontend (Angular 22.3) + i18n**: Node 24, `npm ci`, `npm run i18n:check`, `npm run build`, `npm test -- --watch=false`.<br>3) **Verify Docker image**: `docker/build-push-action@v7` + Buildx GHA layer cache для єдиного образу API+SPA. |
| **[`cd.yml`](../.github/workflows/cd.yml)** | Ручний `workflow_dispatch` з `main` або `develop` (`dev` / `staging` / `prod`, `up` / `preview`) | Azure OIDC login → Docker build & push (`ghcr.io` або ACR) → `pulumi preview` (read-only) або `pulumi up` (стан у Azure Blob) → тимчасове правило фаєрволу Azure SQL (`trap cleanup EXIT`) + `LangLab.Migrator` (3 ретраї для Serverless auto-resume) → post-deploy smoke test (`/health/live`, `/health/ready`, `/api/languages`, `/`). |
| **[`a11y.yml`](../.github/workflows/a11y.yml)** | Ручний `workflow_dispatch` | Збирає Angular у `wwwroot`, піднімає SQL Server 2022 + `LangLab.Migrator` + живий `LangLab.Api`, чекає `/health/ready` і запускає Playwright WCAG 2.1 AA `axe-core` аудит публічних та авторизованих маршрутів. |

```mermaid
flowchart LR
    PR["PR -> develop"]
    CI_BE["CI: Backend .NET 11\nBuild + 175 Tests + Migrator"]
    CI_FE["CI: Frontend Angular 22\ni18n + Build + 53 Vitest"]
    CI_DK["CI: Docker Buildx\nMonolith Image + GHA Cache"]
    MergeDev["Merge у develop"]
    CD_Build["CD: Push Image\nghcr.io/dellik95/langlab-api"]
    CD_Pulumi["CD: Pulumi up\nAzure Container App + SQL + KV"]
    CD_Mig["CD: LangLab.Migrator\n(Temp Firewall + Auto Cleanup)"]
    CD_Smoke["CD: Smoke Checks\n/health/live · /health/ready · /api/languages · /"]

    PR --> CI_BE --> CI_DK
    PR --> CI_FE --> CI_DK
    CI_DK --> MergeDev --> CD_Build --> CD_Pulumi --> CD_Mig --> CD_Smoke
```

---

## 2. Multi-stage Docker моноліт (`src/backend/LangLab.Api/Dockerfile`)

```mermaid
flowchart LR
    S1["Stage 1: node:26-alpine\nnpm ci + ng build\n-> /web/dist/langlab-web/browser"]
    S2["Stage 2: dotnet/sdk:11.0\ndotnet publish -c Release\n-> /app/publish"]
    S3["Stage 3: dotnet/aspnet:11.0 (:8080)\n/app/LangLab.Api.dll + /app/wwwroot"]

    S1 --> S3
    S2 --> S3
```

У рантаймі `LangLab.Api` обслуговує статику з `wwwroot/` (із кешуванням `/i18n/*` на 1 годину) та повертає `index.html` для всіх SPA-маршрутів (крім `/api/*`, `/health/*`, `/hubs/*`, які повертають чесний `404`).

---

## 3. Топологія інфраструктури Azure (`infrastructure/pulumi/`)

Вся інфраструктура описана як код на TypeScript у [`infrastructure/pulumi/index.ts`](../infrastructure/pulumi/index.ts) (стейт зберігається в Azure Blob Storage, автентифікація — через OIDC та User-Assigned Managed Identity без статичних ключів):

```mermaid
flowchart TB
    Internet["HTTPS трафік (TLS)"]
    Envoy["Azure Container Apps Ingress (Envoy)\nПриватна підмережа -> X-Forwarded-For/Proto"]
    CA["Container App: ca-langlab-<env>-api\n0.25 vCPU · 0.5 GiB · Scale-to-zero (0..2/3)"]
    MI["User-Assigned Managed Identity\nid-langlab-<env>-app"]
    KV["Azure Key Vault (kv-langlab-<env>)\nСекрети SQL, JWT, OpenAI"]
    SQL[("Azure SQL Serverless (GP_S_Gen5)\nFree Offer · Auto-pause 60 хв\nBackup retention 7d (dev) / 35d (prod)")]
    Blob[("Azure Storage Account\nМедіа / Бекапи / Pulumi State")]
    OpenAI["Azure OpenAI (swedencentral)\nPasswordless RBAC via Managed Identity"]
    Monitor["Log Analytics (0.1 GB/day cap)\n+ Application Insights (50% sampling)\n+ SLO Alerts (ErrorRate >1%, P95 >1000ms)"]

    Internet --> Envoy --> CA
    CA --> MI
    MI -->|Secret Refs| KV
    MI -->|Entra ID RBAC| OpenAI
    CA --> SQL
    CA --> Blob
    CA -.-> Monitor
```

### FinOps оптимізація (Free-first)
- **Container Apps Consumption**: `minReplicas = 0` (scale-to-zero, у межах безкоштовної квоти 180k vCPU-s та 2M запитів/міс).
- **Azure SQL Serverless**: безкоштовна пропозиція (`sqlUseFreeOffer = true`), авто-пауза через 60 хв бездіяльності.
- **Redis & ACR вимкнені за замовчуванням** (`enableRedis = false`, `enableAcr = false`) — використовується безкоштовний `ghcr.io` та L1 `HybridCache`.
- **Log Analytics**: ліміт `0.1 GB/день` (~3 GB/міс при безкоштовному ліміті 5 GB/міс).

---

## 4. Спостережуваність (Observability & System Ops)

- **OpenTelemetry (`LangLabTelemetry.cs`):** єдина реєстрація трейсів (`ASP.NET Core`, `HttpClient`, `LangLab.Ai.AgentFramework`) та метрик (`LangLab.Api.Http`, `LangLab.Ai.Gateway`, `LangLab.Privacy.Retention`) з опційним експортом по OTLP (`OTEL_EXPORTER_OTLP_ENDPOINT`).
- **Кореляція запитів:** кожен HTTP-відгук містить заголовок `X-Trace-Id`, а всі `ProblemDetails` та аудит-записи містять відповідний `traceId`.
- **Health Checks:**
  - `GET /health/live` — liveness probe без запитів до БД (виключений із трейсингу, щоб не засмічувати телеметрію).
  - `GET /health/ready` — перевіряє готовність SQL Server (`DatabaseReadinessHealthCheck`).
- **Адмін-панель System Ops (`/admin/system`):** перегляд стану залежностей, статистики сховища та таблиць, запусків фонових джобів, `SystemSettings`, `FeatureFlags` і пошуку по аудит-логах за `traceId` або `action`.

---

## 5. Операційні Runbooks (Azure Dev)

### Ручний запуск `ContentImporter` проти Azure Dev SQL (через Entra ID)

> **Правило безпеки:** завжди відкривайте тимчасове правило фаєрволу лише для свого IP і **обов’язково видаляйте його у блоці `finally`**.

```powershell
$rg = 'rg-langlab-dev'; $srv = 'sql-langlab-dev-eu'; $rule = 'ops-temp-session'
$ip = (Invoke-RestMethod 'https://api.ipify.org').Trim()
az sql server firewall-rule create -g $rg -s $srv -n $rule --start-ip-address $ip --end-ip-address $ip -o none
try {
    $env:LANGLAB_SQL_ACCESS_TOKEN = (az account get-access-token --resource https://database.windows.net/ --query accessToken -o tsv).Trim()
    $conn = "Server=tcp:$srv.database.windows.net,1433;Initial Catalog=LangLab;Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;"
    dotnet run --project src/backend/tools/ContentImporter/LangLab.ContentImporter.csproj -- `
      --source src/backend/tools/ContentImporter/SeedData/spanish `
      --connection $conn --publish
} finally {
    Remove-Item Env:LANGLAB_SQL_ACCESS_TOKEN -ErrorAction SilentlyContinue
    az sql server firewall-rule delete -g $rg -s $srv -n $rule -o none
}
```

### Перезапуск активної ревізії Container App (скидання L1 кешу)

```powershell
$rev = (az containerapp revision list -g rg-langlab-dev -n ca-langlab-dev-api --query "[?properties.active].name | [0]" -o tsv).Trim()
az containerapp revision restart -g rg-langlab-dev -n ca-langlab-dev-api --revision $rev
```
