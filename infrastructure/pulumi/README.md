# LangLab Azure EU Infrastructure (Pulumi — Free-Tier First)

Provisions LangLab `dev`, `staging`, and `prod` cloud resources in **Azure `westeurope`** (EU GDPR data residency), engineered for **Free Tier / Ultra-Low-Cost FinOps**:

| Resource | Tier / Configuration | Estimated Monthly Cost |
| --- | --- | --- |
| **Container Apps (API & Web)** | Consumption plan, `minReplicas: 0` (scale-to-zero), `0.25 vCPU / 0.5 GiB` | **$0** (180k vCPU-s, 360k GiB-s & 2M reqs/mo free) |
| **Azure SQL Database** | Serverless Free Offer (`GP_S_Gen5`, `useFreeLimit: true`, auto-pause `60m`) | **$0** (100k vCore-s & 32 GB/mo free) |
| **Caching (`enableRedis: false`)** | In-memory `IMemoryCache` (Azure Redis opt-in via `enableRedis: true`) | **$0** (saves ~$16/mo) |
| **Container Registry (`enableAcr: false`)** | Free `ghcr.io` images (Azure ACR opt-in via `enableAcr: true`) | **$0** (saves ~$5/mo) |
| **Log Analytics + App Insights** | 30-day free retention, `dailyQuotaGb: 0.1` (~3 GB/mo), 50% sampling | **$0** (within 5 GB/mo free grant) |
| **Key Vault (Standard)** | RBAC-only, soft-delete 90d, purge protection in `prod` | **~$0.05** |
| **Storage Account (`Standard_LRS`)** | StorageV2, private blobs, soft-delete + prod versioning | **~$0.10–$0.50** |
| **Azure Monitor SLO Alerts** | Email Action Group + 4 Scheduled Query Rules (5xx, p95, readiness, queue) | **~$0.50–$1.50** |
| **Azure AI Translator** | Single-service TextTranslation F0 in the owning stack (dev by default) | **2 million characters/month included** |
| **Azure OpenAI EU (`swedencentral`)** | `gpt-4.1-nano` pay-per-token (zero idle cost) | **Pay-per-use** |

**Total baseline idle/low-traffic cost:** **~$0.50–$2.00 / month** per environment.

## Included Components

- `src/LangLab.Infrastructure.BuildingBlocks/DataProtection.cs` — SQL PITR backup retention (`7d` staging / `35d` prod, `12h` diff -> `RPO <= 1h`), SQL LTR (`4w`/`3m` in prod), Storage soft-delete + versioning, least-privilege Managed Identity RBAC (`Key Vault Secrets User`, `Storage Blob Data Contributor`, optional `AcrPull`), and `CanNotDelete` resource locks in `prod`.
- `src/LangLab.Infrastructure.BuildingBlocks/Monitoring.cs` — Shared Azure Monitor Action Group + 4 SLO alerts (`5xx > 1% / 5m`, `p95 > 1000ms / 5m`, `/health/ready` fail `> 2m`, background email/outbox/retention errors) wired for both `staging` and `prod`.

## Solution

- `App` is the Pulumi entry point.
- `Core` composes the Azure infrastructure and exports stack outputs.
- `Shared` reads typed stack settings.
- `BuildingBlocks` defines the data protection and monitoring components.

The .NET program uses the existing `langlab-azure` project, stack YAML files, Azure Blob backend and Azure Native provider version. Before the first update of an existing stack, preview it against the current checkpoint and confirm the plan has no unexpected replacements or deletions.

## Dev state encryption

The `dev` stack stores state in Azure Blob Storage. A dedicated Key Vault in the state resource group protects the Pulumi data key. The dev configuration pins a key version in `secretsprovider`. Keep that version available throughout the lifetime of every checkpoint and backup encrypted with it. The application vault has a separate lifecycle.

Use PowerShell 7.4+ and a personal Azure CLI login for local configuration. The operator needs access to the state backend and `Key Vault Crypto User` on the state key. The CD job uses the Azure CLI session from GitHub OIDC. Neither path requires a dev passphrase. To verify the existing stack without changing integration credentials, run from the repository root:

```powershell
./infrastructure/scripts/configure-deployment-secrets.ps1 -Environment dev -SkipGitHub -SkipGoogle -SkipStripe
```

Run dev CD from `develop` using a revision with the matching provider. The script and workflow check the existing checkpoint before writing stack settings. If the check fails, verify the subscription, state container, checkout and key access. Recover a missing vault or key version before proceeding. Never initialize over an existing stack.

For key rotation, pause deployments, back up the encrypted checkpoint and matching YAML, then use [Pulumi's provider migration](https://www.pulumi.com/docs/iac/concepts/secrets/secrets-providers/#changing-the-secrets-provider-for-a-stack) with the new key version. Verify configuration decryption and resource identity before publishing the updated YAML. Retain the old provider for older checkpoints. The historical dev passphrase is needed only for recovery of pre-migration history. `-RotateEnvironmentSecrets` does not rotate stack encryption.

## Usage

```bash
cd infrastructure/pulumi
dotnet build LangLab.Infrastructure.slnx

# Staging (Free-Tier defaults, Redis OFF, ACR OFF)
pulumi stack select staging
pulumi config set --secret langlab:sqlAdminPassword "<strong-password>"
pulumi config set --secret langlab:jwtSigningKey "<64-char-secret>"
pulumi preview --stack staging
pulumi up --stack staging

# Production (EU westeurope, CanNotDelete locks ON, 35d SQL backups, Redis OFF)
pulumi stack select prod
pulumi config set --secret langlab:sqlAdminPassword "<strong-prod-password>"
pulumi config set --secret langlab:jwtSigningKey "<64-char-prod-secret>"
pulumi config set langlab:alertEmail "you@domain.com"
pulumi preview --stack prod
pulumi up --stack prod
```

To opt in to Azure Cache for Redis or Azure Container Registry later:

```bash
pulumi config set langlab:enableRedis true --stack prod
pulumi config set langlab:enableAcr true --stack prod
```

Translation provider setup, shared F0 accounts, Google credentials, migrations and live checks are documented in the [translation module runbook](../../docs/architecture/translations.md).

## Deployment secrets, Google sign-in, and Stripe billing

Run the setup script from the repository root in PowerShell.

```powershell
.\infrastructure\scripts\configure-deployment-secrets.ps1 -Environment dev
```

From the `infrastructure` directory, use `.\scripts\configure-deployment-secrets.ps1 -Environment dev` instead.

Use authenticated Azure CLI (`az login`), GitHub CLI (`gh auth login`), Pulumi CLI, and Stripe CLI (`stripe login`) sessions. For an existing environment, enter the current credentials exactly, including any leading or trailing spaces in passwords and staging/production passphrases. If Azure cannot read the configured public URL, supply `-PublicAppUrl`. The script falls back to the ingress hostname only when the lookup succeeds and the URL is unset.

- **GitHub Actions** holds only the core CI/CD and migrator credentials: repository Azure OIDC secrets (`AZURE_CLIENT_ID`, `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID`) and environment secrets (`PULUMI_CONFIG_PASSPHRASE` for staging and prod, `SQL_ADMIN_PASSWORD`, `JWT_SIGNING_KEY`, `BOOTSTRAP_ADMIN_EMAIL`, `BOOTSTRAP_ADMIN_PASSWORD`).
- **Pulumi stack config (`Pulumi.<env>.yaml`)** holds the environment-specific integration settings encrypted by the stack secrets provider:
  - **Google OIDC:** `langlab:googleOidcClientId` and secret `langlab:googleOidcClientSecret` -> Key Vault `google-oidc-secret` -> Container App `Oidc__Google__ClientId` and `Oidc__Google__ClientSecret`. The script displays the exact callback URI (`<PublicAppUrl>/api/auth/oidc/google/callback`) to register in [Google Auth Platform](https://console.cloud.google.com/auth/clients). Local Angular development uses `http://localhost:4200/api/auth/oidc/google/callback`.
  - **Stripe Embedded Checkout** uses the optional public setting `langlab:stripePublishableKey` from the same Stripe account and mode. Omit it to keep hosted Checkout.
  - **Stripe billing:** secrets `langlab:stripeSecretKey` and `langlab:stripeWebhookSecret` -> Key Vault `stripe-secret-key` and `stripe-webhook-secret` -> Container App `Billing__Provider=Stripe`, `Billing__Stripe__SecretKey`, and `Billing__Stripe__WebhookSecret`. When Stripe CLI is authenticated, the script creates the webhook endpoint (`<PublicAppUrl>/api/billing/webhooks/stripe`) for `checkout.session.completed`, `checkout.session.async_payment_succeeded`, `invoice.paid`, `customer.subscription.updated`, `invoice.payment_failed`, `customer.subscription.deleted`, and `charge.refunded`, and pipes the returned `whsec_...` signing secret directly into Pulumi. Enter the permanent Stripe Secret/Restricted key (`sk_test_...`/`rk_test_...` for dev/staging, `sk_live_...`/`rk_live_...` for prod) from Stripe Dashboard at the prompt. Pass `-RecreateStripeWebhook` to replace an existing endpoint and rotate its signing secret.
  - **Optional flags:** `-GoogleTranslation` stores `langlab:googleTranslationProject` and secret `langlab:googleTranslationServiceAccountJson` in Pulumi. `-AzureOpenAiApiKey` stores secret `langlab:azureOpenAiApiKey` for stacks not using managed identity. `-SkipGitHub`, `-SkipGoogle`, `-SkipStripe`, and `-Force` allow targeted updates.

Commit the updated `infrastructure/pulumi/Pulumi.<env>.yaml` (secrets are stored as Pulumi ciphertexts), merge to the deployment branch, and run **CD (Azure via Pulumi)** for the environment. The workflow decrypts `Pulumi.<env>.yaml` automatically using `PULUMI_CONFIG_PASSPHRASE`. Check `GET /api/auth/oidc/providers` for `google.ready: true` and `GET /api/billing/status` for active Stripe billing.

## Lesson search

The dev stack uses single-region Cosmos DB Serverless for vector search. Requests and storage are billed by usage. No throughput is reserved. The embedding deployment uses the EU data zone. Stacks that enable vectors without setting `langlab:knowledgeServerless` use a free-tier account with a dedicated 400 RU/s container and require a free-tier slot in the subscription.

The stack provisions a 1536-dimensional `text-embedding-3-small` deployment on the configured Azure OpenAI account. Set `langlab:azureOpenAiEndpoint` to the HTTPS endpoint before enabling vectors. For an existing model, set `langlab:knowledgeEmbeddingDeployment` and `langlab:knowledgeEmbeddingDimensions` to match its output. The same dimension count configures Cosmos and the API. Embedding requests incur separate Azure OpenAI charges. After deployment, reindex published lessons from the admin search settings to populate the container.

With vectors disabled, lesson search uses SQL. Plans without tutor access always use SQL search. The SQL migration creates a full-text index when the database engine supports it. Local SQL installations without that component search persisted lesson tokens.
