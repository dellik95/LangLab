# CI/CD, Azure Infrastructure (Pulumi) & Operations

**Language / Мова:** [Українська](../operations-and-ci-cd.md) | **English**

This document explains how **LangLab** is built, verified, containerized, and deployed to Azure (`westeurope`) using GitHub Actions and Pulumi with a free-first FinOps design.

---

## 1. GitHub Actions Workflows (`.github/workflows/`)

| Workflow | Trigger | Pipeline Steps |
|---|---|---|
| **[`ci.yml`](../../.github/workflows/ci.yml)** | `push` & `pull_request` to `develop` and `main` | 1) **Backend (.NET 11) + Migrations**: Release build (warnings as errors), 175 unit/contract/API/architecture tests, real `LangLab.Migrator` execution against SQL Server 2022.<br>2) **Frontend (Angular 22.3) + i18n**: Node 24, `npm ci`, `npm run i18n:check`, `npm run build`, `npm test -- --watch=false`.<br>3) **Verify Docker image**: `docker/build-push-action@v7` + Buildx GHA layer cache for the unified API+SPA image. |
| **[`cd.yml`](../../.github/workflows/cd.yml)** | Manual `workflow_dispatch` from `main` or `develop` (`dev` / `staging` / `prod`, `up` / `preview`) | Azure OIDC login → Docker build & push (`ghcr.io` or ACR) → `pulumi preview` (read-only) or `pulumi up` (Azure Blob state) → temporary Azure SQL firewall rule (`trap cleanup EXIT`) + `LangLab.Migrator` (3 retries for Serverless resume) → post-deploy smoke checks (`/health/live`, `/health/ready`, `/api/languages`, `/`). |
| **[`a11y.yml`](../../.github/workflows/a11y.yml)** | Manual `workflow_dispatch` | Builds Angular into `wwwroot`, starts SQL Server 2022 + `LangLab.Migrator` + live `LangLab.Api`, polls `/health/ready`, and runs Playwright WCAG 2.1 AA `axe-core` audit across public & authenticated routes. |

```mermaid
flowchart LR
    PR["PR -> develop"]
    CI_BE["CI: Backend .NET 11\nBuild + 175 Tests + Migrator"]
    CI_FE["CI: Frontend Angular 22\ni18n + Build + 53 Vitest"]
    CI_DK["CI: Docker Buildx\nMonolith Image + GHA Cache"]
    MergeDev["Merge to develop"]
    CD_Build["CD: Push Image\nghcr.io/dellik95/langlab-api"]
    CD_Pulumi["CD: Pulumi up\nAzure Container App + SQL + KV"]
    CD_Mig["CD: LangLab.Migrator\n(Temp Firewall + Auto Cleanup)"]
    CD_Smoke["CD: Smoke Checks\n/health/live · /health/ready · /api/languages · /"]

    PR --> CI_BE --> CI_DK
    PR --> CI_FE --> CI_DK
    CI_DK --> MergeDev --> CD_Build --> CD_Pulumi --> CD_Mig --> CD_Smoke
```

---

## 2. Multi-Stage Docker Monolith (`src/backend/LangLab.Api/Dockerfile`)

```mermaid
flowchart LR
    S1["Stage 1: node:26-alpine\nnpm ci + ng build\n-> /web/dist/langlab-web/browser"]
    S2["Stage 2: dotnet/sdk:11.0\ndotnet publish -c Release\n-> /app/publish"]
    S3["Stage 3: dotnet/aspnet:11.0 (:8080)\n/app/LangLab.Api.dll + /app/wwwroot"]

    S1 --> S3
    S2 --> S3
```

---

## 3. Azure Cloud Topology (`infrastructure/pulumi/`)

Defined as TypeScript IaC in [`infrastructure/pulumi/index.ts`](../../infrastructure/pulumi/index.ts) using passwordless OIDC and User-Assigned Managed Identity:

```mermaid
flowchart TB
    Internet["HTTPS Traffic (TLS)"]
    Envoy["Azure Container Apps Ingress (Envoy)\nPrivate subnet -> X-Forwarded-For/Proto"]
    CA["Container App: ca-langlab-<env>-api\n0.25 vCPU · 0.5 GiB · Scale-to-zero (0..2/3)"]
    MI["User-Assigned Managed Identity\nid-langlab-<env>-app"]
    KV["Azure Key Vault (kv-langlab-<env>)\nSQL, JWT & OpenAI Secrets"]
    SQL[("Azure SQL Serverless (GP_S_Gen5)\nFree Offer · Auto-pause 60m\nBackup retention 7d (dev) / 35d (prod)")]
    Blob[("Azure Storage Account\nMedia / Backups / Pulumi State")]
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

### FinOps Defaults (Free-First)
- **Container Apps Consumption:** `minReplicas = 0` (scale-to-zero within 180k vCPU-s & 2M req/month free grant).
- **Azure SQL Serverless:** `sqlUseFreeOffer = true`, auto-pause after 60 minutes idle.
- **Redis & ACR off by default** (`enableRedis = false`, `enableAcr = false`) — uses free `ghcr.io` and L1 `HybridCache`.
- **Log Analytics cap:** `0.1 GB/day` (~3 GB/month, inside the 5 GB/month free tier).

---

## 4. Observability & Operational Runbooks

- **OpenTelemetry (`LangLabTelemetry.cs`):** single OTel registration capturing ASP.NET Core, HttpClient, `LangLab.Ai.AgentFramework` traces, and `LangLab.Api.Http` / `LangLab.Ai.Gateway` / `LangLab.Privacy.Retention` metrics.
- **Health Probes:** `GET /health/live` (liveness, excluded from tracing) and `GET /health/ready` (SQL Server readiness check).
- **System Ops (`/admin/system`):** live dependency checks, storage metrics, background job runs, `SystemSettings`, `FeatureFlags`, and `traceId`/`action` audit log search.

### Sync Curriculum to Azure Dev SQL (Entra ID)

> **Security Rule:** Always scope temporary firewall rules to your current IP and remove them inside `finally`.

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

### Restart Active Container App Revision

```powershell
$rev = (az containerapp revision list -g rg-langlab-dev -n ca-langlab-dev-api --query "[?properties.active].name | [0]" -o tsv).Trim()
az containerapp revision restart -g rg-langlab-dev -n ca-langlab-dev-api --revision $rev
```
