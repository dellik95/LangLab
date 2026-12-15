# LangLab Local Stack via Pulumi for Docker

Declaratively provisions the complete local E2E LangLab Docker environment using `Pulumi.Docker` (.NET 11) and a **local Pulumi state backend** (no Pulumi Cloud or Azure account required).

## What Gets Provisioned

- Dedicated Docker bridge network (`langlab-pulumi-net`) & 5 persistent volumes (`sql-data`, `redis-data`, `speech-blobs`, `tts-models`, `ollama-models`)
- **SQL Server 2022**, **Redis 7**, **Azurite** (Azure Blob emulator), **Mailpit** (SMTP + UI)
- **Piper Neural TTS** + `tts-init` voice pre-loader (`es_ES-davefx-medium`, `es_ES-sharvard-medium`)
- **Ollama** + `ollama-init` model puller (`qwen2.5:1.5b` chat LLM + `nomic-embed-text` embedding model)
- Local container builds & init jobs (when `enableFullApp: true`, default):
  1. `migrator` — waits for SQL Server readiness, applies EF Core migrations across all 4 modules, seeds banks & bootstraps `admin@langlab.local`
  2. `content-importer` — idempotently imports & publishes all 3 Spanish courses (24 modules, 93 illustrated lessons)
  3. `app` — unified ASP.NET Core 11 API + Angular 22 SPA on **http://localhost:5081** (wired to Ollama LLM, Ollama Embeddings, Piper TTS, Azurite, SQL, Redis, Mailpit)
- **Google & Stripe Secrets:** stored encrypted via `pulumi config set --secret` and mounted directly into `/run/secrets/` (`chmod 0400`) inside the `app` container — never printed in diffs or outputs.

## Quick Start

```powershell
# Optional: configure encrypted Google & Stripe secrets (also populates Docker Compose secrets)
./infrastructure/scripts/configure-local-secrets.ps1 `
  -GoogleClientId "your-id.apps.googleusercontent.com" `
  -GoogleClientSecret "GOCSPX-..." `
  -StripeSecretKey "sk_test_..." `
  -StripePublishableKey "pk_test_..." `
  -UseStripeCli

cd infrastructure/pulumi-docker

# 1. Use local filesystem state (no cloud login needed)
pulumi login --local
$env:PULUMI_CONFIG_PASSPHRASE = "langlab-local-dev"

# 2. Select or create the `local` stack
pulumi stack select local --create

# 3. Provision the full E2E local stack
pulumi up --yes

# 4. Inspect endpoints
pulumi stack output
```

### Tear Down

```powershell
pulumi destroy --yes
```
