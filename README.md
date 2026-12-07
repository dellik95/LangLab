# LangLab

AI-powered multi-language learning platform (launching with Spanish `es`, with Ukrainian `uk` and English `en` interface languages).

## Quick Start (Local Development)

### Prerequisites
- [.NET 11 SDK](https://dotnet.microsoft.com/)
- [Node.js 22+](https://nodejs.org/) & npm
- [Docker Desktop / Rancher Desktop](https://www.docker.com/)

### 1. Start Infrastructure & Apply Migrations
```powershell
Copy-Item .env.example .env
./infrastructure/local/up.ps1
```
This starts **SQL Server** (`localhost,14333`, persistent volume `langlab-sql-data`), **Redis** (`localhost:63799`), and **Mailpit** (`http://localhost:8025` for local activation & password-reset emails), then applies EF Core migrations via `LangLab.Migrator`.

### 2. Run Backend API (.NET 11)
```powershell
dotnet run --project src/backend/LangLab.Api --urls http://localhost:5080
```
- Liveness: `GET http://localhost:5080/health/live`
- Readiness: `GET http://localhost:5080/health/ready`
- OpenAPI: `GET http://localhost:5080/openapi/v1.json`

### 3. Run Frontend SPA (Angular + Tailwind CSS v4)
```powershell
cd src/frontend/langlab-web
npm ci
npm start
```
Open `http://localhost:4200` (proxies `/api`, `/health`, and `/hubs` to `http://localhost:5080`).

### 4. Build & Test Commands
```powershell
# Backend (Release build + unit, contract, architecture, and SQL Testcontainers tests)
dotnet restore src/backend/LangLab.slnx
dotnet build src/backend/LangLab.slnx -c Release
dotnet test src/backend/LangLab.slnx -c Release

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
