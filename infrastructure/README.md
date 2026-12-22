# LangLab Infrastructure & Azure Deployment Runbook

This directory holds the local development stack, Pulumi Azure IaC program, disaster recovery tools, and bootstrap scripts for reproducible cloud deployments.

## Directory Layout

- [local/](local/README.md) runs the desktop stack using [Pulumi for Docker](pulumi-docker/README.md).
- [ci/run.ps1](ci/run.ps1) runs the same checks locally and on manual GitHub dispatch.
- `pulumi/` — Pulumi Azure Native .NET program (`Pulumi.dev.yaml`, `Pulumi.staging.yaml`, `Pulumi.prod.yaml`).
- `scripts/bootstrap-azure-github.ps1` — Idempotent bootstrap script that configures Azure OIDC, Pulumi Blob state backend, RBAC roles, and GitHub Environment variables/secrets.
- `recovery/` — Disaster recovery & backup verification runbooks.

---

## One-Time Environment Bootstrap (Reproducible Procedure)

### Prerequisites

1. **Azure CLI** (`az`) logged into the target subscription:
   ```powershell
   az login
   az account show
   ```
2. **GitHub CLI** (`gh`) logged into GitHub with `repo`, `workflow`, and `write:packages` scopes:
   ```powershell
   gh auth login
   gh auth status
   ```
3. **PowerShell 7.4+** for Azure provisioning and secret configuration.
4. **Pulumi CLI** (`pulumi`) — optional locally; installed automatically by GitHub Actions during CD.

### Automated Setup (Recommended)

Run the idempotent bootstrap script from the repository root:

```powershell
# Azure dev
.\infrastructure\scripts\bootstrap-azure-github.ps1 -Environment dev

# Use -RotateEnvironmentSecrets only when intentionally rotating application credentials
.\infrastructure\scripts\bootstrap-azure-github.ps1 -Environment prod -AdminEmail "test@example.com"
```

Azure AI uses the application's managed identity when a resource ID is configured. For key-based access, use [Pulumi configuration](pulumi/README.md) with `configure-deployment-secrets.ps1 -AzureOpenAiApiKey`.

### What the Bootstrap Script Configures Step-by-Step

1. **Azure Resource Providers:** Registers `Microsoft.App`, `Microsoft.Sql`, `Microsoft.KeyVault`, `Microsoft.OperationalInsights`, `Microsoft.Insights`, `Microsoft.AlertsManagement`, and `Microsoft.Storage`.
2. **Pulumi Remote State (Azure Blob Storage — ~$0.02/mo):**
   - Resource Group: `rg-langlab-pulumi-state` (`westeurope`)
   - Storage Account: `stlanglabpulumistate` (`Standard_LRS`, TLS 1.2, private blobs)
   - Blob Container: `pulumi-state`
   - Backend URL: `azblob://pulumi-state?storage_account=stlanglabpulumistate`
3. **GitHub Actions OIDC (Passwordless Azure Login):**
   - Entra ID App Registration + Service Principal: `langlab-github-oidc`
   - Federated Identity Credentials for `dev`, `staging`, `prod` environments and `develop` branch using GitHub's immutable ID subject claim (`repo:<owner>@<ownerId>/<repo>@<repoId>:environment:<env>`).
4. **Azure RBAC Roles on OIDC Service Principal:**
   - `Contributor` (subscription scope — provisions `rg-langlab-<env>` and Azure resources)
   - `User Access Administrator` (subscription scope — allows Pulumi `LangLabDataProtection` to assign least-privilege Managed Identity roles on Key Vault, Storage & Azure OpenAI)
   - `Key Vault Secrets Officer` (subscription scope — allows Pulumi to write runtime secrets into `kv-langlab<env>`)
   - `Storage Blob Data Contributor` (scoped to `stlanglabpulumistate`)
   - `Key Vault Crypto User` on the versioned dev state key for the operator and OIDC service principal. The key is provisioned in the state resource group by [initialize-dev-state-key.ps1](scripts/initialize-dev-state-key.ps1), outside the application stack.
5. **GitHub Repository Variables & Secrets:**

| Scope | Kind | Name | Purpose |
| --- | --- | --- | --- |
| Repository | Variable | `PULUMI_STATE_RG` | Resource group of Pulumi state storage (`rg-langlab-pulumi-state`) |
| Repository | Variable | `PULUMI_STATE_STORAGE_ACCOUNT` | Storage account name (`stlanglabpulumistate`) |
| Repository | Variable | `PULUMI_STATE_CONTAINER` | Blob container name (`pulumi-state`) |
| Repository | Variable | `SQL_ADMIN_LOGIN` | Azure SQL admin username (`langlabadmin`) |
| Repository | Secret | `AZURE_CLIENT_ID` | Entra ID OIDC App Client ID |
| Repository | Secret | `AZURE_TENANT_ID` | Entra ID Tenant ID |
| Repository | Secret | `AZURE_SUBSCRIPTION_ID` | Target Azure Subscription ID |
| Env (`staging`/`prod`) | Secret | `PULUMI_CONFIG_PASSPHRASE` | Unlocks the corresponding stack. Dev uses [Azure Key Vault](pulumi/README.md#dev-state-encryption). |
| Env (`dev`/`staging`/`prod`) | Secret | `SQL_ADMIN_PASSWORD` | Azure SQL administrator password |
| Env (`dev`/`staging`/`prod`) | Secret | `JWT_SIGNING_KEY` | 64-char HMAC-SHA256 JWT signing key |
| Env (`dev`/`staging`/`prod`) | Secret | `BOOTSTRAP_ADMIN_EMAIL` | Initial administrator email for `LangLab.Migrator` |
| Env (`dev`/`staging`/`prod`) | Secret | `BOOTSTRAP_ADMIN_PASSWORD` | Initial administrator password for `LangLab.Migrator` |

---

## CI/CD Flow

- Run `pwsh -File infrastructure/ci/run.ps1` before merging. [CI](../.github/workflows/ci.yml) is manual only. Choose a job with `workflow_dispatch` once the workflow is on the default branch.
- **Accessibility Audit (`.github/workflows/a11y.yml`):** Manual-only (`workflow_dispatch`) Playwright + axe-core WCAG 2.1 AA audit.
- Run `./deploy.ps1 desktop` or `./deploy.ps1 dev` at the repository root to preview. Append `-Apply` after reviewing the plan. Desktop runs locally. Dev dispatches [CD](../.github/workflows/cd.yml) with the personal GitHub CLI login and prints the run link. A dispatch alone does not confirm deployment.
- Select an up-to-date `develop` checkout for dev. Staging and production retain their manual workflows on `main` and `develop`. Deployments are serialized per environment.
- Dev builds the image and migrator, stops the existing app, runs the database upgrades, then applies Pulumi. The workflow resumes the app and removes the temporary SQL rule on exit. Smoke checks cover the API and SPA. On cancellation verify the app is running and remove any leftover SQL rule named `gh-runner-<run-id>-<attempt>`.

## Known Azure EU Operational Notes

- **Azure SQL in `westeurope`:** Some Pay-as-you-go subscriptions return `RegionDoesNotAllowProvisioning` when creating new SQL Servers in `westeurope`. Use `langlab:sqlLocation: francecentral` (still EU GDPR, ~10ms latency to `westeurope`) and a unique `langlab:sqlServerName` (e.g. `sql-langlab-dev-eu`).
- **First-time Container Apps Environment creation:** Provisioning `cae-langlab-<env>` for the very first time can take 10–35 minutes in Azure. Subsequent deploys take ~3–4 minutes.
- **Scale-to-zero & SQL auto-pause:** Dev uses `minReplicas: 0` and SQL Serverless auto-pause (`60m`), so the first request after idle periods may take 15–40 seconds to warm up.
