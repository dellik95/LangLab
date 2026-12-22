# Getting Started & Local Development

**Language / Мова:** [Українська](../getting-started.md) | **English**

This guide covers how to set up **LangLab** locally, apply database migrations, import curriculum content, run the API + Angular SPA, and execute all test suites.

---

## 1. Prerequisites

| Tool | Recommended Version | Purpose |
|---|---|---|
| **.NET SDK** | `11.0.x` (GA) | Backend (.NET 11 / C# 15), EF Core migrations, CLI tools & tests |
| **Node.js & npm** | Node `24 LTS` or `26+`, `npm 11.x` | Angular 22.3 SPA, Vitest, Playwright E2E |
| **Pulumi CLI / PowerShell** | 3.x / 7.4+ | Desktop deployment and CI |
| **Docker Desktop** | Current | Local containers: SQL Server 2022, Redis 7, Mailpit, Piper TTS |
| **Git & GitHub CLI (`gh`)** | Current | Branching, PRs, GitHub Actions checks |
| **Azure CLI (`az`)** *(optional)* | Current | Azure Dev migrations, Container Apps operations |

---

## 2. Local Environment Topology

```mermaid
flowchart LR
    Browser["localhost:5080"]
    subgraph Docker["Pulumi (langlab-desktop)"]
        API["LangLab.Api + Angular SPA"]
        AI["Ollama (:11434)"]
        Blobs["Azurite (:10000)"]
        SQL[("SQL Server 2022\nlocalhost:14333")]
        Redis[("Redis 7\nlocalhost:63799")]
        Mailpit["Mailpit SMTP (:1025)\nWeb UI (:8025)"]
        Piper["Piper Neural TTS\nlocalhost:5055"]
    end

    Browser --> API
    API --> AI
    API --> Blobs
    API --> SQL
    API --> Redis
    API -->|Verification & reminder emails| Mailpit
    API -->|L3 audio synthesis| Piper
```

---

## 3. Step-by-Step Local Setup

### Step 1. Configure Environment Variables (`.env`)

Copy [`.env.example`](../../.env.example) to `.env` at the repository root (`.env` is gitignored — never commit real secrets):

```powershell
if (!(Test-Path .env)) { Copy-Item .env.example .env }
```

On first use, `-Initialize` prompts for four [Pulumi secrets](../../infrastructure/local/README.md#desktop-secrets). Keep only public settings in `.env`.

| Setting | Source or default | Description |
|---|---|---|
| `sqlSaPassword` | Pulumi Config | SQL Server |
| `jwtSigningKey` | Pulumi Config | JWT signing key |
| `ttsApiKey` | Pulumi Config | Local Piper key |
| `BootstrapAdmin__Email` | `.env` | First administrator email (idempotent seed) |
| `bootstrapAdminPassword` | Pulumi Config | First administrator password |
| `PublicApp__BaseUrl` | `http://localhost:5080` in Docker, `http://localhost:4200` for the standalone frontend | Frontend base URL for emails, OIDC & CSRF origin check |
| `Speech__Provider` | `OpenAiCompatible` | `OpenAiCompatible` (local Piper) or `AzureSpeech` / `Disabled` |
| `Smtp__Host` / `Smtp__Port` | `localhost` / `1025` | Local Mailpit SMTP catcher (Web UI: `http://localhost:8025`) |

> Pulumi uses Ollama for chat and embeddings. The standalone API defaults to `AI:Provider=Mock` and `AI:EmbeddingProvider=None`. See the [local stack settings](../integrations-and-local-stack.md) for provider configuration.

### Step 2. Start the desktop stack

The following commands are for a fresh database. To reuse existing volumes, first follow the [adoption guide](../../infrastructure/local/README.md).

```powershell
./infrastructure/local/up.ps1 -Initialize -Preview -ImportContent
./infrastructure/local/up.ps1 -ImportContent
Invoke-RestMethod http://localhost:5080/health/ready
```

Pulumi runs migrations before starting [LangLab](http://localhost:5080). Use `./infrastructure/local/up.ps1` for routine updates. Add `-ImportContent` only to publish course material.

## 4. Local Development Accounts

| Role | Email | Password | Access |
|---|---|---|---|
| **Administrator** | `BootstrapAdmin__Email` | `bootstrapAdminPassword` (Pulumi) | Full access to `/app`, `/admin`, and all plan entitlements |
| **Student** | Register via `/auth/register` | Any (>= 8 chars) | Verification email appears in Mailpit (`http://localhost:8025`) |

---

## 5. Verification & Test Commands

Run [local CI](../../infrastructure/ci/README.md).

```powershell
pwsh -File infrastructure/ci/run.ps1
```

## 6. Troubleshooting

1. **`InvalidOperationException: Jwt:SigningKey must be configured...`** — Set `$env:ASPNETCORE_ENVIRONMENT = 'Development'` or provide a custom >= 32-char `Jwt__SigningKey`.
2. **SQL Server connection refused (`localhost,14333`)** — Run `docker ps --filter name=langlab-desktop-` and wait for `langlab-desktop-sqlserver` to become `healthy`.
3. **Verification / reset emails not arriving** — Open Mailpit at `http://localhost:8025`.
4. **No TTS audio playback** — Check that `langlab-desktop-tts` is healthy (`http://localhost:5055/healthz`) and `Speech__Provider=OpenAiCompatible`.
