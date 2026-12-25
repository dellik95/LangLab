#requires -Version 7.4
[CmdletBinding()]
param(
    [ValidateSet('all', 'infrastructure', 'backend', 'frontend', 'stack')]
    [string]$Job = 'all'
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$root = (Resolve-Path "$PSScriptRoot/../..").Path
$backend = 'src/backend/LangLab.slnx'
$web = 'src/frontend/langlab-web'
$e2e = 'tests/e2e'

function Invoke-InDirectory([string] $Path, [scriptblock] $Run) {
    Push-Location -LiteralPath $Path
    try { & $Run } finally { Pop-Location }
}

function Remove-TestContainers {
    $prevPref = $PSNativeCommandUseErrorActionPreference
    $PSNativeCommandUseErrorActionPreference = $false
    try {
        foreach ($label in 'langlab.testcontainer=true', 'org.testcontainers=true') {
            $ids = docker ps -aq --filter "label=$label" 2>$null
            if ($ids) {
                docker rm --force --volumes @ids 2>$null | Out-Null
            }
        }
    } finally {
        $PSNativeCommandUseErrorActionPreference = $prevPref
    }
}

function Invoke-BackendChecks {
    dotnet build $backend -c Release -warnaserror
    dotnet test $backend -c Release --no-build --filter 'Category!=Integration&LiveProvider!=Required' `
        --logger 'trx;LogFileName=backend-tests.trx' -- RunConfiguration.TreatNoTestsAsError=true
    try {
        dotnet test src/backend/LangLab.Api.Tests -c Release --no-build --filter 'Category=Integration&LiveProvider!=Required' `
            --logger 'trx;LogFileName=integration-tests.trx' -- RunConfiguration.TreatNoTestsAsError=true
    } finally {
        Remove-TestContainers
    }
}

function Invoke-WebChecks {
    npm ci
    npm run i18n:check
    npm run check:boundaries
    npx tsc --noEmit -p tsconfig.app.json
    npx tsc --noEmit -p tsconfig.spec.json
    npm run build
    npm test -- --watch=false
}

function Get-TestUrl([string] $Container, [int] $Port) {
    $binding = docker port $Container "$Port/tcp"
    if ($binding -notmatch '^127\.0\.0\.1:\d+$') { throw "Unexpected port for $Container" }
    return "http://$binding"
}

function Invoke-StackChecks {
    # Build from the same Dockerfiles as the desktop stack. Use image IDs so concurrent runs never share a mutable tag.
    $tools = 'infrastructure/local/Dockerfile.tools'
    $api = docker build -q -f src/backend/LangLab.Api/Dockerfile .
    $migrator = docker build -q -f $tools --target migrator .
    $importer = docker build -q -f $tools --target importer .

    $network = "langlab-ci-$([Guid]::NewGuid().ToString('N'))"
    $containers = [Collections.Generic.List[string]]::new()
    function Start-TestService([string] $Name, [string[]] $Options) {
        $id = docker run -d --rm --label langlab.testcontainer=true --name "$network-$Name" --network $network --network-alias $Name @Options
        $containers.Add($id)
    }

    $env:MSSQL_SA_PASSWORD = 'Db!' + [Guid]::NewGuid().ToString('N')
    $env:E2E_ADMIN_EMAIL = $env:BootstrapAdmin__Email = 'test@example.com'
    $env:E2E_ADMIN_PASSWORD = $env:BootstrapAdmin__Password = 'Admin!' + [Guid]::NewGuid().ToString('N')
    $env:Jwt__SigningKey = [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(48))
    $env:ConnectionStrings__DefaultConnection = "Server=sqlserver,1433;Database=LangLabCi;User Id=sa;Password=$env:MSSQL_SA_PASSWORD;TrustServerCertificate=True;Encrypt=False"
    $db = @('--rm','--network',$network,'-e','ConnectionStrings__DefaultConnection')
    docker network create $network | Out-Null
    try {
        Start-TestService sqlserver @('-e','ACCEPT_EULA=Y','-e','MSSQL_SA_PASSWORD',
            '--health-cmd','SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -C -b -Q "SELECT 1"',
            '--health-interval=2s','--health-retries=45','mcr.microsoft.com/mssql/server:2025-latest')
        Start-TestService redis @('redis:7-alpine')
        Start-TestService mailpit @('-p','127.0.0.1::8025','axllent/mailpit:latest')
        $deadline = [DateTime]::UtcNow.AddMinutes(2)
        while ((docker inspect "$network-sqlserver" --format '{{.State.Health.Status}}') -ne 'healthy') {
            if ([DateTime]::UtcNow -gt $deadline) { throw 'CI SQL Server readiness timeout' }
            Start-Sleep -Seconds 2
        }
        foreach ($pass in 1..2) {
            docker run @db -e BootstrapAdmin__Email -e BootstrapAdmin__Password -e 'BootstrapAdmin__DisplayName=LangLab CI' $migrator
        }
        docker run @db -e ConnectionStrings__Redis=redis:6379 $importer
        Start-TestService app @('-p','127.0.0.1::8080','-e','ConnectionStrings__DefaultConnection','-e','Jwt__SigningKey',
            '-e','ASPNETCORE_ENVIRONMENT=Development','-e','ConnectionStrings__Redis=redis:6379',
            '-e','AI__Provider=Mock','-e','AI__EmbeddingProvider=None','-e','Knowledge__Provider=None',
            '-e','Knowledge__SyncInterval=00:00:02','-e','Translation__Provider=AI','-e','Billing__Provider=Disabled',
            '-e','Smtp__Host=mailpit','-e','Smtp__Port=1025','-e','Smtp__UseSsl=false','-e','Smtp__FromEmail=test@example.com',$api)

        $env:E2E_API_URL = $env:E2E_BASE_URL = Get-TestUrl "$network-app" 8080
        $env:MAILPIT_URL = Get-TestUrl "$network-mailpit" 8025
        $deadline = [DateTime]::UtcNow.AddMinutes(2)
        do {
            try {
                $ready = (Invoke-WebRequest "$env:E2E_BASE_URL/health/ready" -TimeoutSec 3 -SkipHttpErrorCheck).StatusCode -eq 200
            } catch { $ready = $false }
            if ($ready) { break }
            if ([DateTime]::UtcNow -gt $deadline -or (docker inspect "$network-app" --format '{{.State.Running}}') -ne 'true') {
                throw 'CI API did not become ready'
            }
            Start-Sleep -Seconds 2
        } while ($true)
        Invoke-InDirectory $e2e { npm run test:stack -- --workers=1 }
    } finally {
        # Only clean up containers created by this invocation, including their anonymous volumes.
        $PSNativeCommandUseErrorActionPreference = $false
        foreach ($id in $containers) { docker rm --force --volumes $id | Out-Null }
        docker network rm $network | Out-Null
        Remove-TestContainers
    }
}

# Keep the caller's environment intact even when running from an interactive PowerShell session.
$original = [Environment]::GetEnvironmentVariables()
Push-Location -LiteralPath $root
try {
    $env:AI__Provider = 'Mock'
    $env:NG_CLI_ANALYTICS = 'false'
    if ($Job -in 'all','infrastructure') {
        dotnet build infrastructure/pulumi/LangLab.Infrastructure.slnx -c Release -warnaserror
        dotnet build infrastructure/pulumi-docker/LangLab.Infrastructure.Docker.slnx -c Release -warnaserror
    }
    if ($Job -in 'all','backend') { Invoke-BackendChecks }
    if ($Job -in 'all','frontend') { Invoke-InDirectory $web { Invoke-WebChecks } }
    if ($Job -in 'all','frontend','stack') {
        Invoke-InDirectory $e2e {
            npm ci
            if ($env:GITHUB_ACTIONS -eq 'true') { npx playwright install --with-deps chromium }
            else { npx playwright install chromium }
            if ($Job -ne 'stack') { npm run test:mocked -- --workers=2 }
        }
    }
    if ($Job -in 'all','stack') { Invoke-StackChecks }
} finally {
    Pop-Location
    foreach ($key in 'AI__Provider','NG_CLI_ANALYTICS','MSSQL_SA_PASSWORD','E2E_ADMIN_EMAIL','BootstrapAdmin__Email',
        'E2E_ADMIN_PASSWORD','BootstrapAdmin__Password','Jwt__SigningKey','ConnectionStrings__DefaultConnection',
        'E2E_API_URL','E2E_BASE_URL','MAILPIT_URL') {
        [Environment]::SetEnvironmentVariable($key, $original[$key])
    }
}
