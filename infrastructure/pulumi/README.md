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

## Lesson search

The dev stack defaults to SQL lesson search because the subscription’s Cosmos DB free-tier slot is in use. Set `langlab:enableKnowledgeVectors` to true in a stack with an available free-tier slot and a supported embedding deployment. Pulumi provisions a single-region Cosmos DB for NoSQL free-tier account, a dedicated 400 RU/s container and data access for the API managed identity. Azure allows one free-tier account per subscription. The deployment requires an available free-tier slot.

The stack provisions a 1536-dimensional `text-embedding-3-small` deployment on the configured Azure OpenAI account. Set `langlab:knowledgeEmbeddingDeployment` to reuse an existing compatible deployment. Embedding requests incur separate Azure OpenAI charges. After deployment, reindex published lessons from the admin search settings to populate the container.

With vectors disabled, lesson search uses SQL. Plans without tutor access always use SQL search. The SQL migration creates a full-text index when the database engine supports it. Local SQL installations without that component search persisted lesson tokens.
