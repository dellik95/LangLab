# Getting Started & Local Development

**Language / Мова:** [Українська](../getting-started.md) | **English**

This guide covers how to set up **LangLab** locally, apply database migrations, import curriculum content, run the API + Angular SPA, and execute all test suites.

---

## 1. Prerequisites

| Tool | Recommended Version | Purpose |
|---|---|---|
| **.NET SDK** | `11.0.x` (GA) | Backend (.NET 11 / C# 15), EF Core migrations, CLI tools & tests |
| **Node.js & npm** | Node `24 LTS` or `26+`, `npm 11.x` | Angular 22.3 SPA, Vitest, Pulumi IaC, Playwright E2E |
| **Docker Desktop** | Current | Local containers: SQL Server 2022, Redis 7, Mailpit, Piper TTS |
| **Git & GitHub CLI (`gh`)** | Current | Branching, PRs, GitHub Actions checks |
| **Azure CLI (`az`)** *(optional)* | Current | Azure Dev migrations, Container Apps operations |

---

## 2. Local Environment Topology

```mermaid
flowchart LR
    Browser["Browser (localhost:4200)"]
    NG["Angular Dev Server (:4200)\nproxy.conf.json -> /api, /hubs, /health"]
    API["LangLab.Api (.NET 11 :5080)\nASPNETCORE_ENVIRONMENT=Development"]

    subgraph Docker["Docker Compose (langlab-local)"]
        SQL[("SQL Server 2022\nlocalhost:14333")]
        Redis[("Redis 7\nlocalhost:63799")]
        Mailpit["Mailpit SMTP (:1025)\nWeb UI (:8025)"]
        Piper["Piper Neural TTS\nlocalhost:5055"]
    end

    Browser --> NG
    NG -->|REST + SignalR WS| API
    API --> SQL
    API -.->|optional L2| Redis
    API -->|Verification & reminder emails| Mailpit
    API -->|L3 audio synthesis| Piper
```

---

## 3. Step-by-Step Local Setup

### Step 1. Configure Environment Variables (`.env`)

Copy [`.env.example`](../../.env.example) to `.env` at the repository root (`.env` is gitignored — never commit real secrets):

```powershell
Copy-Item .env.example .env
```

Key environment variables:

| Variable | Local Default | Description |
|---|---|---|
| `ConnectionStrings__DefaultConnection` | `Server=localhost,14333;Database=LangLab;...` | SQL Server connection string |
| `Jwt__SigningKey` | `LangLab_Local_Development_Signing_Key_...` | JWT signing secret (outside `Development`/`Testing`, a unique >= 32-char secret is enforced at startup) |
| `BootstrapAdmin__Email` | `admin@langlab.local` | First administrator email (idempotent seed) |
| `BootstrapAdmin__Password` | `Admin_Dev_Pass123!` | First administrator password |
| `PublicApp__BaseUrl` | `http://localhost:4200` | Frontend base URL for emails, OIDC & CSRF origin check |
| `Speech__Provider` | `OpenAiCompatible` | `OpenAiCompatible` (local Piper) or `AzureSpeech` / `Disabled` |
| `Smtp__Host` / `Smtp__Port` | `localhost` / `1025` | Local Mailpit SMTP catcher (Web UI: `http://localhost:8025`) |

> Docker Compose uses Ollama for chat and embeddings. The standalone API defaults to `AI:Provider=Mock` and `AI:EmbeddingProvider=None`. See the [local stack settings](../integrations-and-local-stack.md) for provider configuration.

### Step 2. Start Docker Infrastructure

```powershell
docker compose up -d
```

Wait until all 4 services report `healthy`:
- **SQL Server 2022**: `localhost:14333` (`sa` / `LangLab_Dev_Pass123!`)
- **Redis 7**: `localhost:63799`
- **Mailpit Web UI**: `http://localhost:8025`
- **Piper Neural TTS**: `http://localhost:5055`

### Step 3. Apply EF Core Migrations & Seed Baseline Data

Load `.env` into your PowerShell session and run `LangLab.Migrator`:

```powershell
Get-Content .env | ForEach-Object {
  if ($_ -match '^\s*([^#][^=]+)=(.*)$') {
    [Environment]::SetEnvironmentVariable($matches[1].Trim(), $matches[2].Trim(), 'Process')
  }
}

dotnet run --project src/backend/tools/LangLab.Migrator/LangLab.Migrator.csproj
```

`LangLab.Migrator` idempotently applies migrations for all 4 modules (`IdentityDbContext`, `ContentDbContext`, `AiDbContext`, `BillingDbContext`) and seeds roles, the language registry, billing plans (`free`, `pro`, `team`), 8 AI agents, and the bootstrap admin account.

### Step 4. Import Spanish Curriculum Content (A1, A2, B1)

```powershell
dotnet run --project src/backend/tools/ContentImporter/LangLab.ContentImporter.csproj -- `
  --source src/backend/tools/ContentImporter/SeedData/spanish `
  --publish
```

Populates and publishes 3 full courses with dedicated programs:
- **A1 (`spanish-starter-a1`)** — *"Повна базова програма"* (8 modules, 39 illustrated lessons, demo preview + final A1 exam)
- **A2 (`spanish-everyday-a2`)** — *"Життя та подорожі"* (8 modules, 30 illustrated lessons)
- **B1 (`spanish-fluency-b1`)** — *"Кар’єра та вільне спілкування"* (8 modules, 24 illustrated lessons)

### Step 5. Start the Backend API (`.NET 11`)

> **Important:** Outside `Development` / `Testing`, a startup guard blocks running with the default dev `Jwt:SigningKey`. Always pass `ASPNETCORE_ENVIRONMENT=Development` when using `--no-launch-profile`.

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet run --project src/backend/LangLab.Api/LangLab.Api.csproj --no-launch-profile --urls http://localhost:5080
```

Health & API docs endpoints:
- Live probe: `http://localhost:5080/health/live`
- Readiness probe (SQL Server check): `http://localhost:5080/health/ready`
- OpenAPI JSON (Development only): `http://localhost:5080/openapi/v1.json`

### Step 6. Start the Frontend (`Angular 22.3`)

In a second terminal:

```powershell
Set-Location src/frontend/langlab-web
npm ci
npx ng serve --port 4200
```

Open `http://localhost:4200`. All `/api/*`, `/hubs/*`, and `/health/*` requests are proxied to `http://localhost:5080` via `proxy.conf.json`.

---

## 4. Local Development Accounts

| Role | Email | Password | Access |
|---|---|---|---|
| **Administrator** | `admin@langlab.local` | `Admin_Dev_Pass123!` | Full access to `/app`, `/admin`, and all plan entitlements |
| **Student** | Register via `/auth/register` | Any (>= 8 chars) | Verification email appears in Mailpit (`http://localhost:8025`) |

---

## 5. Verification & Test Commands

```powershell
# 1. Release backend build (warnings as errors)
dotnet build src/backend/LangLab.slnx --configuration Release

# 2. All backend unit, contract, API & architecture tests (175 tests)
dotnet test src/backend/LangLab.slnx --configuration Release --no-build --filter "FullyQualifiedName!~MigrationsIntegrationTests"

# 3. Frontend UK/EN i18n key parity check (1470 keys)
Set-Location src/frontend/langlab-web
npm run i18n:check

# 4. Frontend production build (75 lazy chunks)
npm run build

# 5. Frontend Vitest unit test suite (26 files, 53 tests)
npx ng test --watch=false

# 6. Playwright E2E & WCAG 2.1 AA axe-core audit (against running server)
Set-Location ../../tests/e2e
npm ci
npm run test:a11y
```

---

## 6. Troubleshooting

1. **`InvalidOperationException: Jwt:SigningKey must be configured...`** — Set `$env:ASPNETCORE_ENVIRONMENT = 'Development'` or provide a custom >= 32-char `Jwt__SigningKey`.
2. **SQL Server connection refused (`localhost,14333`)** — Run `docker compose ps` and wait for `langlab-sqlserver` to become `healthy`.
3. **Verification / reset emails not arriving** — Open Mailpit at `http://localhost:8025`.
4. **No TTS audio playback** — Check that `langlab-tts` is healthy (`http://localhost:5055/healthz`) and `Speech__Provider=OpenAiCompatible`.
