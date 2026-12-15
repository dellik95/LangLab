# LangLab Local Stack (Docker Compose & Pulumi Docker)

Full end-to-end local stack with **zero cloud dependencies** for local services and **native secret storage** for external services (Google & Stripe):

- **SQL Server 2022** (`langlab-sqlserver`) + automatic EF Core migrations (`migrator`) + 93-lesson Spanish A1/A2/B1 seed import (`content-importer`)
- **Redis 7** (`langlab-redis`) — cache & distributed state
- **Azurite** (`langlab-azurite`) — local Azure Blob Storage for cached TTS audio & media blobs
- **Piper Neural TTS** (`langlab-tts` + `tts-init`) — automatically pre-warms Spanish voice models (`es_ES-davefx-medium`, `es_ES-sharvard-medium`)
- **Ollama AI + Embeddings** (`langlab-ollama` + `ollama-init`) — automatically pulls real local LLM (`qwen2.5:1.5b`) and embedding model (`nomic-embed-text`) for full local E2E AI Tutor, Roleplay, Exercise Generator, Writing Review, AI Translation, and semantic RAG search
- **Mailpit** (`langlab-mailpit`) — captures verification & reset emails
- **External Services (Google OIDC, Google Translation, Stripe)** — loaded via read-only Docker Secrets (`/run/secrets/`) in Compose or encrypted Pulumi Secrets in `infrastructure/pulumi-docker`

## Step 1 — Initialize Local Secrets (Once)

```powershell
# Creates empty gitignored secret placeholders (required once for Docker Compose)
./infrastructure/scripts/configure-local-secrets.ps1 -InitOnly

# Or populate real local dev/test credentials for BOTH Docker Compose and Pulumi Docker:
./infrastructure/scripts/configure-local-secrets.ps1 `
  -GoogleClientId "your-id.apps.googleusercontent.com" `
  -GoogleClientSecret "GOCSPX-..." `
  -GoogleTranslationProject "your-gcp-project" `
  -GoogleServiceAccountPath "C:\path\to\sa.json" `
  -StripeSecretKey "sk_test_..." `
  -StripePublishableKey "pk_test_..." `
  -UseStripeCli
```

## Option A — Docker Compose

```powershell
# Infrastructure + local models only (for IDE debugging of API/Angular)
docker compose up -d

# Full containerized E2E stack (builds images, pulls LLM+Embedding+TTS models, migrates DB, imports 93 lessons, starts app)
docker compose --profile full up -d --build
```

## Option B — Pulumi for Docker (`infrastructure/pulumi-docker`)

See [`infrastructure/pulumi-docker/README.md`](../pulumi-docker/README.md) to run the exact same full stack via `pulumi up` using a local Pulumi state backend and encrypted Pulumi secrets.

## Local Endpoints (Docker Compose)

| Service | URL / Port | Notes |
| --- | --- | --- |
| LangLab Web & API | http://localhost:5080 | Unified Angular SPA + .NET 11 API |
| Health (live / ready) | http://localhost:5080/health/live · `/health/ready` | Checks app & SQL connectivity |
| Ollama (LLM + Embeddings) | http://localhost:11434/v1 | `qwen2.5:1.5b` + `nomic-embed-text` |
| Piper Neural TTS | http://localhost:5055/healthz | Spanish ONNX voices preloaded |
| Azurite Blob Storage | `127.0.0.1:10000` | Speech audio cache blobs |
| Mailpit Web UI | http://localhost:8025 | Local email inbox |
| SQL Server 2022 | `localhost,14333` | User: `sa`, DB: `LangLab` |
| Redis 7 | `localhost:63799` | Cache & distributed state |
