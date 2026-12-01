# LangLab Azure MVP Infrastructure (Pulumi)

Provisions all LangLab MVP cloud resources in **Azure `westeurope`** (EU GDPR residency):

- Resource Group (`rg-langlab-<env>`)
- Log Analytics Workspace + Application Insights
- Azure Key Vault (RBAC + soft delete)
- Azure Container Registry (`acr`)
- Azure SQL Server + Azure SQL Database (TLS 1.2+)
- Azure Cache for Redis (TLS 1.2+)
- Azure Storage Account (private blobs, TLS 1.2+)
- Azure Container Apps Environment + `api` and `web` Container Apps with `/health/live` and `/health/ready` probes

## Usage

```bash
cd infrastructure/pulumi
npm install
pulumi stack select staging
pulumi config set --secret langlab:sqlAdminPassword "<strong-password>"
pulumi config set --secret langlab:jwtSigningKey "<64-char-secret>"
pulumi preview
pulumi up
```
