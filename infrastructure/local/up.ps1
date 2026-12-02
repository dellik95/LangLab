#!/usr/bin/env pwsh
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repoRoot = Resolve-Path (Join-Path $PSScriptRoot '..\..')
$envFile = Join-Path $repoRoot '.env'
$envExample = Join-Path $repoRoot '.env.example'

if (-not (Test-Path $envFile)) {
    Write-Host "Creating .env from .env.example..."
    Copy-Item $envExample $envFile
}

Get-Content $envFile | ForEach-Object {
    if ($_ -match '^\s*([^#][^=]+)=(.*)$') {
        [Environment]::SetEnvironmentVariable($Matches[1].Trim(), $Matches[2].Trim(), 'Process')
    }
}

$requiredVars = @('LANGLAB_SQL_SA_PASSWORD', 'ConnectionStrings__DefaultConnection')
foreach ($var in $requiredVars) {
    if ([string]::IsNullOrWhiteSpace([Environment]::GetEnvironmentVariable($var))) {
        throw "Missing required environment variable '$var'. Check .env against .env.example."
    }
}

Write-Host "Starting local dependencies (sqlserver, redis, mailpit)..."
docker compose -f (Join-Path $repoRoot 'docker-compose.yml') --env-file $envFile up -d --wait
if ($LASTEXITCODE -ne 0) {
    throw "Docker Compose failed to start dependencies. Check port conflicts for SQL ($env:LANGLAB_SQL_PORT), Redis ($env:LANGLAB_REDIS_PORT), or Mailpit ($env:LANGLAB_MAILPIT_SMTP_PORT/$env:LANGLAB_MAILPIT_UI_PORT)."
}

Write-Host "Applying EF Core module migrations via LangLab.Migrator..."
dotnet run --project (Join-Path $repoRoot 'src\backend\tools\LangLab.Migrator') -- $env:ConnectionStrings__DefaultConnection
if ($LASTEXITCODE -ne 0) {
    throw "Database migrations failed. Aborting startup."
}

Write-Host ""
Write-Host "Local infrastructure is ready:"
Write-Host "  SQL Server : localhost,$($env:LANGLAB_SQL_PORT)"
Write-Host "  Redis      : localhost:$($env:LANGLAB_REDIS_PORT)"
Write-Host "  Mailpit UI : http://localhost:$($env:LANGLAB_MAILPIT_UI_PORT)"
Write-Host ""
Write-Host "Start API : dotnet run --project src/backend/LangLab.Api --urls http://localhost:$($env:LANGLAB_API_PORT)"
Write-Host "Start SPA : cd src/frontend/langlab-web && npm start"
