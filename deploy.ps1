#requires -Version 7.4
[CmdletBinding()]
param(
    [Parameter(Mandatory, Position=0)][ValidateSet('desktop','dev')][string]$Stack,
    [switch]$Apply,
    [switch]$Initialize,
    [switch]$ImportContent,
    [string]$EnvFile = "$PSScriptRoot/.env"
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
if ($Stack -eq 'dev') {
    if ($Initialize -or $ImportContent -or $PSBoundParameters.ContainsKey('EnvFile')) {
        throw 'Initialize, ImportContent and EnvFile are desktop options.'
    }
    Push-Location -LiteralPath $PSScriptRoot
    try {
        $repo = gh repo view --json nameWithOwner --jq .nameWithOwner
        if ((gh api user --jq .login) -ine ($repo -split '/')[0]) {
            throw 'Select the personal GitHub account of the repository owner before running CD.'
        }
        $revision = gh api "repos/$repo/commits/develop" --jq .sha
        if (!$revision -or $revision -cne (git rev-parse HEAD) -or @(git status --porcelain).Count) {
            throw 'Dev deploys the current remote develop commit. Use a clean, up-to-date checkout.'
        }
        $action = if ($Apply) { 'up' } else { 'preview' }
        Write-Host "Dispatching $action for $repo dev at develop ($revision). Follow the returned Actions URL."
        gh workflow run cd.yml --repo $repo --ref develop -f environment=dev -f "pulumi_action=$action"
    } finally {
        Pop-Location
    }
    return
}

$root = $PSScriptRoot
. "$root/infrastructure/local/desktop-stack.ps1"
$previous = @{}

function Set-DeployVariable([string] $Name, [string] $Value) {
    if (!$previous.ContainsKey($Name)) { $previous[$Name] = [Environment]::GetEnvironmentVariable($Name) }
    [Environment]::SetEnvironmentVariable($Name, $Value)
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
    if ($env:LANGLAB_STRIPE_LISTENER -eq 'true') {
        if ($env:Billing__Provider -ne 'Stripe') { throw 'The listener requires Billing__Provider=Stripe.' }
        $images.STRIPE = $stripeCliImage
    }
    if ($env:LANGLAB_SPEECH_ANALYSIS -ne 'false') {
        $model = $env:LANGLAB_SPEECH_MODEL ?? 'base'
        Set-DeployVariable LANGLAB_IMAGE_SPEECH (docker build -q --provenance=false --build-arg "MODEL=$model" infrastructure/local/speech)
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
            if ($Apply -and $container -notlike "langlab-$stack-*") {
                throw "$name is in use by $container. Stop the previous stack before switching."
            }
        }
    }
}

$EnvFile = (Resolve-Path -LiteralPath $EnvFile).Path
Push-Location -LiteralPath $root
try {
    foreach ($line in Get-Content -LiteralPath $EnvFile) {
        if ($line -match '^\s*((?:LANGLAB_|AI__|Speech__|Translation__|Knowledge__|Billing__|Jwt__|BootstrapAdmin__|Smtp__|CatalogCache__)\w+)\s*=(.*)$') {
            $name = $Matches[1]
            if ($name -match '(?:Password|SigningKey|ApiKey|Api_Key|Secret|ServiceAccountJson)$') { continue }
            $value = $Matches[2].Trim()
            if ($value -match '^"(.*)"$' -or $value -match "^'(.*)'$") { $value = $Matches[1] }
            Set-DeployVariable $name $value
        }
    }
    Set-DeployVariable LANGLAB_IMPORT_CONTENT $ImportContent.IsPresent
    Assert-StorageAvailable
    if ($Initialize) { & "$root/infrastructure/scripts/configure-local-secrets.ps1" -Initialize }
    Resolve-LocalImages
    Invoke-DesktopStack -Run {
        foreach ($key in $required) {
            if ($key -notin $configured) { throw "Missing $key in Pulumi. Run configure-local-secrets.ps1 -Initialize." }
        }
        dotnet build LangLab.Infrastructure.Docker.slnx -c Release -warnaserror
        if ($Initialize) { pulumi install --non-interactive }
        if ($Apply) {
            pulumi up @options --yes
            $url = pulumi stack output appUrl --stack $stack --non-interactive
            Invoke-WebRequest "$url/health/ready" -TimeoutSec 20 | Out-Null
            Write-Host "LangLab is ready at $url"
        } else {
            pulumi preview @options
        }
    }
} finally {
    Pop-Location
    foreach ($name in $previous.Keys) {
        [Environment]::SetEnvironmentVariable($name, $previous[$name])
    }
}
