<#
.SYNOPSIS
    Configures local external service secrets (Google OIDC, Google Cloud Translation, Stripe)
    for BOTH Docker Compose (/run/secrets files) and Pulumi for Docker (encrypted Pulumi secrets).

.EXAMPLE
    ./infrastructure/scripts/configure-local-secrets.ps1 -InitOnly

.EXAMPLE
    ./infrastructure/scripts/configure-local-secrets.ps1 `
        -GoogleClientId "12345.apps.googleusercontent.com" `
        -GoogleClientSecret "GOCSPX-..." `
        -StripeSecretKey "sk_test_..." `
        -UseStripeCli
#>
[CmdletBinding()]
param(
    [switch]$InitOnly,
    [string]$GoogleClientId,
    [string]$GoogleClientSecret,
    [string]$GoogleTranslationProject,
    [string]$GoogleServiceAccountPath,
    [string]$StripeSecretKey,
    [string]$StripeWebhookSecret,
    [switch]$UseStripeCli,
    [switch]$SkipPulumi,
    [string]$PulumiStack = "local",
    [string]$PulumiPassphrase = "langlab-local-dev",
    [ValidatePattern('^(?:pk_(?:test|live)_[A-Za-z0-9]+)?$')]
    [string]$StripePublishableKey
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$secretsDir = Join-Path $repoRoot "infrastructure\local\secrets"
$pulumiDir = Join-Path $repoRoot "infrastructure\pulumi-docker"

New-Item -ItemType Directory -Force -Path $secretsDir | Out-Null

$allSecretFiles = @(
    "Oidc__Google__ClientId",
    "Oidc__Google__ClientSecret",
    "AI__AzureAI__ApiKey",
    "AI__OpenAI__ApiKey",
    "AI__Ollama__ApiKey",
    "Translation__Google__Project",
    "Translation__Google__ServiceAccountJson",
    "Billing__Stripe__PublishableKey",
    "Billing__Stripe__SecretKey",
    "Billing__Stripe__WebhookSecret"
)

# Ensure all Docker Compose secret files exist (empty placeholder = disabled cleanly)
foreach ($name in $allSecretFiles) {
    $path = Join-Path $secretsDir $name
    if (-not (Test-Path $path)) {
        [System.IO.File]::WriteAllText($path, "", [System.Text.UTF8Encoding]::new($false))
    }
}

if ($InitOnly) {
    Write-Host "Initialized local Docker secret placeholders in $secretsDir" -ForegroundColor Green
    exit 0
}

if ($UseStripeCli -and [string]::IsNullOrWhiteSpace($StripeWebhookSecret)) {
    if (Get-Command stripe -ErrorAction SilentlyContinue) {
        Write-Host "Reading local Stripe CLI webhook signing secret..." -ForegroundColor Cyan
        $printed = (& stripe listen --print-secret 2>$null | Out-String).Trim()
        if ($printed -match '^whsec_') {
            $StripeWebhookSecret = $printed
            Write-Host "Captured Stripe CLI local webhook secret (whsec_***)." -ForegroundColor Green
        }
        else {
            Write-Warning "Could not read webhook secret from Stripe CLI (run 'stripe login' first)."
        }
    }
    else {
        Write-Warning "Stripe CLI ('stripe') not found in PATH; pass -StripeWebhookSecret manually."
    }
}

$googleSaJson = $null
if (-not [string]::IsNullOrWhiteSpace($GoogleServiceAccountPath)) {
    if (-not (Test-Path $GoogleServiceAccountPath)) {
        throw "Google service account JSON file not found: $GoogleServiceAccountPath"
    }
    $googleSaJson = [System.IO.File]::ReadAllText((Resolve-Path $GoogleServiceAccountPath).Path).Trim()
}

function Write-SecretFile([string]$Name, [string]$Value) {
    if ([string]::IsNullOrWhiteSpace($Value)) { return }
    $path = Join-Path $secretsDir $Name
    [System.IO.File]::WriteAllText($path, $Value.Trim(), [System.Text.UTF8Encoding]::new($false))
    Write-Host "  [Docker secret] Updated $Name" -ForegroundColor DarkGreen
}

Write-SecretFile "Oidc__Google__ClientId" $GoogleClientId
Write-SecretFile "Oidc__Google__ClientSecret" $GoogleClientSecret
Write-SecretFile "Translation__Google__Project" $GoogleTranslationProject
Write-SecretFile "Translation__Google__ServiceAccountJson" $googleSaJson
Write-SecretFile "Billing__Stripe__PublishableKey" $StripePublishableKey
Write-SecretFile "Billing__Stripe__SecretKey" $StripeSecretKey
Write-SecretFile "Billing__Stripe__WebhookSecret" $StripeWebhookSecret

if (-not $SkipPulumi -and (Get-Command pulumi -ErrorAction SilentlyContinue) -and (Test-Path $pulumiDir)) {
    Write-Host "Syncing encrypted secrets into Pulumi Docker stack '$PulumiStack'..." -ForegroundColor Cyan
    Push-Location $pulumiDir
    try {
        $env:PULUMI_CONFIG_PASSPHRASE = $PulumiPassphrase
        & pulumi login --local | Out-Null
        & pulumi stack select $PulumiStack --create | Out-Null

        function Set-PulumiConfig([string]$Key, [string]$Value, [bool]$Secret = $true) {
            if ([string]::IsNullOrWhiteSpace($Value)) { return }
            if ($Secret) {
                $Value.Trim() | & pulumi config set --secret $Key | Out-Null
            }
            else {
                & pulumi config set $Key $Value.Trim() | Out-Null
            }
            Write-Host "  [Pulumi secret] Updated $Key" -ForegroundColor DarkCyan
        }

        Set-PulumiConfig "googleOidcClientId" $GoogleClientId $true
        Set-PulumiConfig "googleOidcClientSecret" $GoogleClientSecret $true
        Set-PulumiConfig "googleTranslationProject" $GoogleTranslationProject $false
        Set-PulumiConfig "googleTranslationServiceAccountJson" $googleSaJson $true
        Set-PulumiConfig "stripePublishableKey" $StripePublishableKey $false
        Set-PulumiConfig "stripeSecretKey" $StripeSecretKey $true
        Set-PulumiConfig "stripeWebhookSecret" $StripeWebhookSecret $true
        if (-not [string]::IsNullOrWhiteSpace($StripeSecretKey)) {
            Set-PulumiConfig "billingProvider" "Stripe" $false
        }
    }
    finally {
        Pop-Location
    }
}

Write-Host "Done! Local Google & Stripe secrets are ready for Docker Compose and Pulumi Docker." -ForegroundColor Green
