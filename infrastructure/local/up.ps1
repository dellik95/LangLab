#requires -Version 7.4
[CmdletBinding()]
param(
    [switch]$Initialize,
    [switch]$Preview,
    [switch]$ImportContent,
    [string]$EnvFile = "$PSScriptRoot/../../.env"
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$root = (Resolve-Path "$PSScriptRoot/../..").Path
$state = Join-Path $HOME '.langlab/pulumi'
$stack = 'desktop'
$previous = @{}

function Set-DeployVariable([string] $Name, [string] $Value) {
    if (!$previous.ContainsKey($Name)) { $previous[$Name] = [Environment]::GetEnvironmentVariable($Name) }
    [Environment]::SetEnvironmentVariable($Name, $Value)
}

function Use-LocalBackend {
    if ($Initialize) { [void][IO.Directory]::CreateDirectory($state) }
    if (!(Test-Path -LiteralPath $state)) { throw 'Use -Initialize for the first desktop deployment.' }
    Set-DeployVariable PULUMI_BACKEND_URL ([Uri]::new($state).AbsoluteUri)
    if ($env:PULUMI_CONFIG_PASSPHRASE_FILE -or $env:PULUMI_CONFIG_PASSPHRASE) { return }
    if (!$IsWindows) { throw 'Set PULUMI_CONFIG_PASSPHRASE_FILE to a private file outside this repository.' }

    # Windows DPAPI binds the generated key to the current user on this computer.
    $key = Join-Path $state 'desktop.dpapi'
    if ($Initialize -and !(Test-Path -LiteralPath $key)) {
        if (Test-Path -LiteralPath "$state/.pulumi/stacks/langlab-local-docker/desktop.json") {
            throw 'The state already exists. Restore its original passphrase.'
        }
        $random = [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
        ConvertTo-SecureString $random -AsPlainText -Force | ConvertFrom-SecureString | Set-Content -LiteralPath $key -NoNewline
    }
    $secure = Get-Content -LiteralPath $key -Raw | ConvertTo-SecureString
    Set-DeployVariable PULUMI_CONFIG_PASSPHRASE ([Net.NetworkCredential]::new('', $secure).Password)
}

function Resolve-LocalImages {
    $images = @{
        SQL = 'mcr.microsoft.com/mssql/server:2022-latest'
        REDIS = 'redis:7-alpine'
        AZURITE = 'mcr.microsoft.com/azure-storage/azurite:3.35.0'
        MAILPIT = 'axllent/mailpit:latest'
        TTS = 'kamilkrawiec/piper-openai-tts:latest'
        CURL = 'curlimages/curl:8.12.1'
        OLLAMA = 'ollama/ollama:latest'
    }
    foreach ($pair in $images.GetEnumerator()) {
        if (!(docker image ls --quiet --no-trunc $pair.Value)) { docker pull $pair.Value }
        Set-DeployVariable "LANGLAB_IMAGE_$($pair.Key)" (docker image inspect --format '{{.Id}}' $pair.Value)
    }
    # Timestamped build attestations would replace identical local containers on every update.
    Set-DeployVariable LANGLAB_IMAGE_APP (docker build -q --provenance=false -f src/backend/LangLab.Api/Dockerfile .)
    Set-DeployVariable LANGLAB_IMAGE_MIGRATOR (docker build -q --provenance=false -f infrastructure/local/Dockerfile.tools --target migrator .)
    if ($ImportContent) {
        Set-DeployVariable LANGLAB_IMAGE_IMPORTER (docker build -q --provenance=false -f infrastructure/local/Dockerfile.tools --target importer .)
    }
}

function Assert-StorageAvailable {
    # A missing adoption setting in another checkout must not silently switch databases.
    $sql = "langlab-$stack-sqlserver"
    if (docker ps --all --filter "name=^/$sql$" --quiet) {
        $current = docker inspect $sql --format '{{range .Mounts}}{{if eq .Destination "/var/opt/mssql"}}{{.Name}}{{end}}{{end}}'
        $prefix = $env:LANGLAB_EXISTING_VOLUME_PREFIX
        if (!$prefix) { $prefix = "langlab-$stack" }
        if ($current -cne "$prefix-sql-data") {
            throw "Desktop SQL uses $current. Check LANGLAB_EXISTING_VOLUME_PREFIX before deploying."
        }
    }
    if (!$env:LANGLAB_EXISTING_VOLUME_PREFIX) { return }
    foreach ($suffix in 'sql-data','redis-data','speech-blobs','tts-models','ollama-models') {
        $name = "$env:LANGLAB_EXISTING_VOLUME_PREFIX-$suffix"
        docker volume inspect $name | Out-Null
        $users = docker ps --filter "volume=$name" --format '{{.Names}}'
        foreach ($container in $users) {
            if (!$Preview -and $container -notlike "langlab-$stack-*") {
                throw "$name is in use by $container. Stop the previous stack before switching."
            }
        }
    }
}

$EnvFile = (Resolve-Path -LiteralPath $EnvFile).Path
Push-Location -LiteralPath $root
try {
    foreach ($line in Get-Content -LiteralPath $EnvFile) {
        if ($line -match '^\s*((?:LANGLAB_|AI__|Speech__|Knowledge__|Billing__|Jwt__|BootstrapAdmin__|Smtp__|CatalogCache__)\w+)\s*=(.*)$') {
            $name = $Matches[1]
            $value = $Matches[2].Trim()
            if ($value -match '^"(.*)"$' -or $value -match "^'(.*)'$") { $value = $Matches[1] }
            Set-DeployVariable $name $value
        }
    }
    Set-DeployVariable LANGLAB_SECRETS_DIR (Join-Path $PSScriptRoot 'secrets')
    Set-DeployVariable LANGLAB_IMPORT_CONTENT $ImportContent.IsPresent
    Assert-StorageAvailable
    Resolve-LocalImages
    Use-LocalBackend

    Set-Location infrastructure/pulumi-docker
    dotnet build LangLab.Infrastructure.Docker.slnx -c Release -warnaserror
    if ($Initialize) {
        pulumi stack select $stack --create --non-interactive
        pulumi install --non-interactive
    }
    pulumi preview --stack $stack --non-interactive
    if (!$Preview) {
        pulumi up --stack $stack --yes --skip-preview --non-interactive
        $url = pulumi stack output appUrl --stack $stack --non-interactive
        Invoke-WebRequest "$url/health/ready" -TimeoutSec 20 | Out-Null
        Write-Host "LangLab is ready at $url"
    }
} finally {
    Pop-Location
    foreach ($name in $previous.Keys) {
        [Environment]::SetEnvironmentVariable($name, $previous[$name])
    }
}
