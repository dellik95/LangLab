# LangLab Release, Rollback & Disaster Recovery Runbook

> **SLO / DR Targets (#91, #92, #93)**
> - **RPO (Recovery Point Objective):** `<= 1 hour` (Azure SQL automated PITR transaction logs every 5–10 minutes; 35-day retention in `prod`)
> - **RTO (Recovery Time Objective):** `<= 4 hours` (verified via isolated `run-dr-drill.ps1`)
> - **Availability / API SLOs:** HTTP 5xx `< 1%` over 5m, p95 latency `< 1000 ms`, `/health/ready` downtime `< 2m`
> - **Data Residency:** EU (`westeurope` for core infra, `swedencentral` for Azure OpenAI)

---

## 1. Standard Release Procedure (`staging` -> `prod`)

1. **Merge to `develop`** triggers CI (`ci.yml`) and Staging CD (`cd.yml`):
   - Immutable Docker images tagged with full Git SHA (`langlab-api:<sha>`, `langlab-web:<sha>`) pushed to `ghcr.io` (or optional ACR).
   - `LangLab.Migrator` executes pending EF Core migrations across `identity`, `content`, and `ai` schemas **before** container rollout; any migration error halts deployment automatically.
   - Azure Container Apps updates API and Web revisions.
   - Smoke check validates `/health/live`, `/health/ready`, and `/api/languages` (`"es"` present).
2. **Promote to `prod`** via manual `workflow_dispatch` (`environment: prod`):
   - Runs `pulumi-preview` gate (`npm run typecheck` + non-destructive `pulumi preview --stack prod`).
   - Requires GitHub Environment `prod` reviewer approval.
   - Runs migrations -> captures previous healthy revision -> rolls out immutable SHA -> runs smoke test.

---

## 2. Immediate Rollback Procedure

### Automatic Rollback
If the post-deploy smoke test fails in `.github/workflows/cd.yml`, the workflow automatically shifts 100% of Container Apps ingress traffic back to `prev.api_revision` and `prev.web_revision`.

### Manual Rollback (CLI)
```bash
# 1. List recent revisions
az containerapp revision list \
  --name ca-langlab-prod-api \
  --resource-group rg-langlab-prod \
  --query "[].{name:name,active:properties.active,created:properties.createdTime}" -o table

# 2. Shift 100% traffic back to the last known-good revision
az containerapp ingress traffic set \
  --name ca-langlab-prod-api \
  --resource-group rg-langlab-prod \
  --revision-weight "<last-good-revision>=100"

az containerapp ingress traffic set \
  --name ca-langlab-prod-web \
  --resource-group rg-langlab-prod \
  --revision-weight "<last-good-web-revision>=100"
```

> **Database Migration Compatibility Rule:** Always use expand-and-contract migrations so the previous API revision continues running cleanly without rolling back schema columns.

---

## 3. Incident Triage with `traceId` (Privacy-Safe)

1. Open the Azure Monitor alert email (from `ag-langlab-<env>`) and note the failing window and alert rule (`5xx-rate`, `p95-latency`, `readiness-fail`, or `queue-email-errors`).
2. Copy the `X-Trace-Id` / `operation_Id` from the API response or Application Insights transaction search.
3. Run a privacy-safe KQL query in Application Insights (student text and secrets are redacted by `PrivacyLogSanitizer` and `SafeAiTelemetryMiddleware`):
```kql
union requests, traces, exceptions
| where operation_Id == "<traceId>"
| project timestamp, itemType, name, resultCode, duration, message, outerMessage
| order by timestamp asc
```
4. Check `/health/ready` to verify SQL connectivity and verify Azure SQL Serverless has not exhausted its monthly Free Offer quota (`freeLimitExhaustionBehavior: AutoPause`).

---

## 4. Disaster Recovery (DR) — SQL & Media Restore

### A. Azure SQL Point-in-Time Restore (PITR)
1. Determine the last clean UTC timestamp before data corruption/loss (within 35 days in `prod`).
2. Restore to a new side-by-side database first (never overwrite blindly):
```bash
az sql db restore \
  --resource-group rg-langlab-prod \
  --server sql-langlab-prod \
  --name LangLab \
  --dest-name LangLab_Restored \
  --time "2026-12-01T10:00:00Z"
```
3. Run canary queries on `LangLab_Restored` (`[identity].[Users]`, `[content].[Languages]`, `[content].[Lessons]`, `[identity].[DataRequests]`).
4. Swap database names (`ALTER DATABASE [LangLab] MODIFY NAME = [LangLab_Corrupted]; ALTER DATABASE [LangLab_Restored] MODIFY NAME = [LangLab];`) and verify `/health/ready` returns `200 OK`.

### B. Azure Storage Blob Recovery (Audio & Media)
Blob soft-delete (`30d` in `prod`) and blob versioning are enabled via `components/data-protection.ts`:
```bash
az storage blob undelete \
  --account-name stlanglabprod \
  --container-name media \
  --name "<blob-path>" \
  --auth-mode login
```

---

## 5. Scheduled DR Verification Drill (Quarterly / Pre-Release)

Run the automated DR drill script to validate actual RPO/RTO and generate a structured `RecoveryRun` JSON artifact:

```powershell
# Local isolated SQL Server backup/restore verification
pwsh -File infrastructure/recovery/run-dr-drill.ps1

# Azure production PITR verification (isolated DB, auto-cleaned)
pwsh -File infrastructure/recovery/run-dr-drill.ps1 -Mode AzurePitr -AzureResourceGroup rg-langlab-prod -AzureSqlServer sql-langlab-prod
```

Every drill outputs `infrastructure/recovery/last-recovery-run.json` containing `runId`, `startedAtUtc`, `completedAtUtc`, `actualRpoMinutes`, `actualRtoMinutes`, `withinSlo`, and `canaryChecks`.
