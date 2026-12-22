# LangLab

AI-powered multi-language learning platform (launching with Spanish `es`, with Ukrainian `uk` and English `en` interface languages).

## Quick Start (Local Development)

Install PowerShell 7.4+, .NET 11, Docker with Linux containers, Pulumi 3 and Node.js 24.

### Deploy desktop or Azure dev

For a fresh workspace, copy `.env.example` to `.env`. Initialization prompts for [encrypted desktop settings](infrastructure/local/README.md#desktop-secrets). For an existing database, follow the [volume adoption instructions](infrastructure/local/README.md) first.

```powershell
# New database only
./deploy.ps1 desktop -Apply -Initialize -ImportContent

# Preview, review the changes, then apply
./deploy.ps1 desktop
./deploy.ps1 desktop -Apply

# Azure dev uses the GitHub CLI from an up-to-date develop checkout
./deploy.ps1 dev
./deploy.ps1 dev -Apply
```

The Azure commands dispatch separate [manual workflows](.github/workflows/cd.yml). Follow each returned link and check the preview before applying. Dev pauses the app for database upgrades. See [deployment details](infrastructure/README.md#cicd-flow).

Open [LangLab](http://localhost:5080) or [Mailpit](http://localhost:8025).

### Local CI

```powershell
pwsh -File infrastructure/ci/run.ps1
```

Use `-Job infrastructure`, `backend`, `frontend` or `stack` for a subset. See the [CI guide](infrastructure/ci/README.md) for prerequisites and manual GitHub dispatch.

### Individual build and test commands
```powershell
# Backend (Release build + unit, contract, architecture, and SQL Testcontainers tests)
dotnet restore src/backend/LangLab.slnx
dotnet build src/backend/LangLab.slnx -c Release
dotnet test src/backend/LangLab.slnx -c Release --filter "LiveProvider!=Required"

# EF Core migrations (always generated via dotnet-ef tool — never hand-edited)
dotnet tool restore
dotnet tool run dotnet-ef migrations add <MigrationName> --project src/backend/Modules/Identity/LangLab.Identity.Infrastructure --startup-project src/backend/tools/LangLab.Migrator --context IdentityDbContext --output-dir Persistence/Migrations

# Frontend
cd src/frontend/langlab-web
npm run build
npm test -- --watch=false
```

## Documentation

- [Documentation Index (Українська)](docs/README.md) · [Documentation Index (English)](docs/en/README.md)
- [Getting Started (UK)](docs/getting-started.md) · [Getting Started (EN)](docs/en/getting-started.md)
- [Architecture Overview (UK)](docs/architecture/README.md) · [Architecture Overview (EN)](docs/en/architecture.md)
- [Backend Reference (UK)](docs/backend.md) · [Backend Reference (EN)](docs/en/backend.md)
- [Frontend Reference (UK)](docs/frontend.md) · [Frontend Reference (EN)](docs/en/frontend.md)
- [Platform Features & Screenshots (UK)](docs/features-overview.md) · [(EN)](docs/en/features-overview.md)
- [Security, Auth & GDPR (UK)](docs/security-and-auth.md) · [(EN)](docs/en/security-and-auth.md)
- [CI/CD & Azure Operations (UK)](docs/operations-and-ci-cd.md) · [(EN)](docs/en/operations-and-ci-cd.md)
- [Multi-language Architecture Conventions (ADR R1–R8)](docs/architecture/multi-language-conventions.md)
- [Contributing & Definition of Done](CONTRIBUTING.md)
