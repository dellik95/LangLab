#requires -Version 7.4
<#
.SYNOPSIS
    Idempotent bootstrap script for LangLab Azure + Pulumi State + GitHub OIDC & Secrets setup.

.DESCRIPTION
    Provisions and configures everything required before running the GitHub Actions CD workflow:
    1. Registers required Azure Resource Providers.
    2. Creates the Azure Storage Account & blob container for free self-managed Pulumi state.
    3. Creates the Entra ID App Registration + Service Principal for GitHub Actions OIDC.
    4. Configures OIDC Federated Credentials using GitHub's immutable owner/repo ID subject format.
    5. Assigns least-needed RBAC roles (Contributor + User Access Administrator on subscription,
       Storage Blob Data Contributor on the Pulumi state storage account).
    6. Creates the target GitHub Environment (dev/staging/prod) and configures repo variables,
       OIDC secrets, and cryptographically generated environment secrets.
    7. For dev, provisions a dedicated Key Vault key alongside the state backend.
    8. Optionally connects an existing Azure OpenAI resource key into the environment secret.

.EXAMPLE
    .\infrastructure\scripts\bootstrap-azure-github.ps1 -Environment dev -AzureOpenAiResourceGroup rg-dellik95-4841 -AzureOpenAiAccountName ai-preparation-resource

.EXAMPLE
    .\infrastructure\scripts\bootstrap-azure-github.ps1 -Environment prod -AdminEmail "admin@langlab.eu" -RotateEnvironmentSecrets:$false
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $false)]
    [ValidateSet("dev", "staging", "prod")]
    [string]$Environment = "dev",

    [Parameter(Mandatory = $false)]
    [string]$Location = "westeurope",

    [Parameter(Mandatory = $false)]
    [string]$StateResourceGroup = "rg-langlab-pulumi-state",

    [Parameter(Mandatory = $false)]
    [string]$StateStorageAccount = "stlanglabpulumistate",

    [Parameter(Mandatory = $false)]
    [string]$StateContainer = "pulumi-state",

    [Parameter(Mandatory = $false)]
    [string]$OidcAppDisplayName = "langlab-github-oidc",

    [Parameter(Mandatory = $false)]
    [string]$SqlAdminLogin = "langlabadmin",

    [Parameter(Mandatory = $false)]
    [string]$AdminEmail = "",

    [Parameter(Mandatory = $false)]
    [string]$AzureOpenAiResourceGroup = "",

    [Parameter(Mandatory = $false)]
    [string]$AzureOpenAiAccountName = "",

    [Parameter(Mandatory = $false)]
    [switch]$RotateEnvironmentSecrets
)

$ErrorActionPreference = "Stop"

function Assert-Tool([string]$Name) {
    if (-not (Get-Command $Name -ErrorAction SilentlyContinue)) {
        throw "Required CLI tool '$Name' was not found in PATH."
    }
}

function New-RandomSecret([int]$Length, [string]$Charset) {
    $bytes = New-Object byte[] $Length
    [System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    $chars = for ($i = 0; $i -lt $Length; $i++) { $Charset[$bytes[$i] % $Charset.Length] }
    return -join $chars
}

Assert-Tool "az"
Assert-Tool "gh"

Write-Host "==> 1. Verifying Azure CLI and GitHub CLI authentication..." -ForegroundColor Cyan
$account = az account show --output json | ConvertFrom-Json
if (-not $account) { throw "Not logged into Azure CLI. Run 'az login' first." }
$subscriptionId = $account.id
$tenantId = $account.tenantId
Write-Host "    Azure Subscription: $($account.name) ($subscriptionId)"
Write-Host "    Azure Tenant:       $tenantId"

$repoInfo = gh api "repos/:owner/:repo" | ConvertFrom-Json
if (-not $repoInfo) { throw "Not logged into GitHub CLI or not inside a GitHub repo. Run 'gh auth login'." }
$repoOwner = $repoInfo.owner.login
$repoOwnerId = $repoInfo.owner.id
$repoName = $repoInfo.name
$repoId = $repoInfo.id
$repoFullName = "$repoOwner/$repoName"
Write-Host "    GitHub Repository:  $repoFullName (ownerId=$repoOwnerId, repoId=$repoId)"

if ([string]::IsNullOrWhiteSpace($AdminEmail)) {
    $AdminEmail = "admin@langlab.$Environment"
}

Write-Host "==> 2. Registering required Azure Resource Providers..." -ForegroundColor Cyan
$providers = @(
    "Microsoft.App",
    "Microsoft.Sql",
    "Microsoft.CognitiveServices",
    "Microsoft.KeyVault",
    "Microsoft.OperationalInsights",
    "Microsoft.Insights",
    "Microsoft.AlertsManagement",
    "Microsoft.Storage"
)
foreach ($provider in $providers) {
    $state = az provider show --namespace $provider --query "registrationState" -o tsv 2>$null
    if ($state -ne "Registered") {
        Write-Host "    Registering $provider..."
        az provider register --namespace $provider --wait | Out-Null
    }
}

Write-Host "==> 3. Ensuring Pulumi State Resource Group & Storage Account..." -ForegroundColor Cyan
az group create `
    --name $StateResourceGroup `
    --location $Location `
    --tags project=LangLab purpose=pulumi-state `
    --output none

$existingSa = az storage account list --resource-group $StateResourceGroup --query "[?name=='$StateStorageAccount'].name | [0]" -o tsv
if (-not $existingSa) {
    $available = az storage account check-name --name $StateStorageAccount --query "nameAvailable" -o tsv
    if ($available -ne "true") {
        throw "Storage account name '$StateStorageAccount' is already taken globally. Pass a unique -StateStorageAccount value."
    }
    az storage account create `
        --name $StateStorageAccount `
        --resource-group $StateResourceGroup `
        --location $Location `
        --sku Standard_LRS `
        --kind StorageV2 `
        --min-tls-version TLS1_2 `
        --allow-blob-public-access false `
        --https-only true `
        --tags project=LangLab purpose=pulumi-state `
        --output none
    if ($LASTEXITCODE -ne 0) { throw "Failed to create state storage account '$StateStorageAccount'." }
}

$saKey = az storage account keys list --resource-group $StateResourceGroup --account-name $StateStorageAccount --query "[0].value" -o tsv
az storage container create --name $StateContainer --account-name $StateStorageAccount --account-key $saKey --output none
if ($LASTEXITCODE -ne 0) { throw "Failed to create blob container '$StateContainer'." }
Write-Host "    Pulumi Backend: azblob://${StateContainer}?storage_account=${StateStorageAccount}"

Write-Host "==> 4. Ensuring Entra ID App Registration & Service Principal ($OidcAppDisplayName)..." -ForegroundColor Cyan
$appId = az ad app list --display-name $OidcAppDisplayName --query "[0].appId" -o tsv
if (-not $appId) {
    $appId = az ad app create --display-name $OidcAppDisplayName --query "appId" -o tsv
    if ($LASTEXITCODE -ne 0) { throw "Failed to create Entra ID app '$OidcAppDisplayName'." }
}
$spObjectId = az ad sp list --filter "appId eq '$appId'" --query "[0].id" -o tsv
if (-not $spObjectId) {
    $spObjectId = az ad sp create --id $appId --query "id" -o tsv
    if ($LASTEXITCODE -ne 0) { throw "Failed to create Service Principal for '$appId'." }
    Start-Sleep -Seconds 5
}
Write-Host "    OIDC App Client ID: $appId"
Write-Host "    SP Object ID:       $spObjectId"

Write-Host "==> 5. Configuring GitHub OIDC Federated Identity Credentials..." -ForegroundColor Cyan
# Note: GitHub OIDC tokens may include immutable numeric IDs (repo:owner@id/repo@id:...).
$subjectPrefix = "repo:${repoOwner}@${repoOwnerId}/${repoName}@${repoId}"
$fics = @(
    @{ name = "github-env-dev"; subject = "${subjectPrefix}:environment:dev"; desc = "GitHub Actions dev environment" },
    @{ name = "github-env-staging"; subject = "${subjectPrefix}:environment:staging"; desc = "GitHub Actions staging environment" },
    @{ name = "github-env-prod"; subject = "${subjectPrefix}:environment:prod"; desc = "GitHub Actions prod environment" },
    @{ name = "github-branch-develop"; subject = "${subjectPrefix}:ref:refs/heads/develop"; desc = "GitHub Actions develop branch" }
)
$existingFics = @(az ad app federated-credential list --id $appId --query "[].name" -o tsv)
foreach ($fic in $fics) {
    $payload = @{
        name        = $fic.name
        issuer      = "https://token.actions.githubusercontent.com"
        subject     = $fic.subject
        description = $fic.desc
        audiences   = @("api://AzureADTokenExchange")
    } | ConvertTo-Json -Compress
    $tmpFile = [System.IO.Path]::GetTempFileName()
    [System.IO.File]::WriteAllText($tmpFile, $payload, (New-Object System.Text.UTF8Encoding($false)))
    try {
        if ($existingFics -contains $fic.name) {
            az ad app federated-credential update --id $appId --federated-credential-id $fic.name --parameters "@$tmpFile" --output none
        } else {
            az ad app federated-credential create --id $appId --parameters "@$tmpFile" --output none
        }
        if ($LASTEXITCODE -ne 0) { throw "Failed to configure federated credential '$($fic.name)'." }
    } finally {
        Remove-Item $tmpFile -Force -ErrorAction SilentlyContinue
    }
}

Write-Host "==> 6. Assigning Azure RBAC roles to OIDC Service Principal..." -ForegroundColor Cyan
az role assignment create --assignee-object-id $spObjectId --assignee-principal-type ServicePrincipal --role "Contributor" --scope "/subscriptions/$subscriptionId" --output none
az role assignment create --assignee-object-id $spObjectId --assignee-principal-type ServicePrincipal --role "User Access Administrator" --scope "/subscriptions/$subscriptionId" --output none
az role assignment create --assignee-object-id $spObjectId --assignee-principal-type ServicePrincipal --role "Key Vault Secrets Officer" --scope "/subscriptions/$subscriptionId" --output none
$saId = az storage account show --name $StateStorageAccount --resource-group $StateResourceGroup --query "id" -o tsv
az role assignment create --assignee-object-id $spObjectId --assignee-principal-type ServicePrincipal --role "Storage Blob Data Contributor" --scope $saId --output none

if ($Environment -eq 'dev') {
    & "$PSScriptRoot/initialize-dev-state-key.ps1" -StateResourceGroup $StateResourceGroup `
        -VaultName "kv-ll-dev-$repoId" -ServicePrincipalObjectId $spObjectId
}

Write-Host "==> 7. Configuring GitHub Environment '$Environment', Variables & Secrets..." -ForegroundColor Cyan
gh api -X PUT "repos/${repoFullName}/environments/${Environment}" --silent

# Shared repository-level variables & OIDC secrets
gh variable set PULUMI_STATE_RG --body $StateResourceGroup
gh variable set PULUMI_STATE_STORAGE_ACCOUNT --body $StateStorageAccount
gh variable set PULUMI_STATE_CONTAINER --body $StateContainer
gh variable set SQL_ADMIN_LOGIN --body $SqlAdminLogin

gh secret set AZURE_CLIENT_ID --body $appId
gh secret set AZURE_TENANT_ID --body $tenantId
gh secret set AZURE_SUBSCRIPTION_ID --body $subscriptionId

$existingEnvSecrets = @(gh secret list --env $Environment --json name --jq ".[].name" 2>$null)
if ($LASTEXITCODE) { throw "Cannot read existing environment secrets." }
$alnum = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789"

function Set-EnvSecretIfNeeded([string]$SecretName, [scriptblock]$ValueFactory) {
    if ($RotateEnvironmentSecrets -or ($existingEnvSecrets -notcontains $SecretName)) {
        $val = & $ValueFactory
        $val | gh secret set $SecretName --env $Environment
        if ($LASTEXITCODE) { throw "Could not set $SecretName." }
        Write-Host "    Set secret [$Environment]: $SecretName"
    } else {
        Write-Host "    Kept existing secret [$Environment]: $SecretName (pass -RotateEnvironmentSecrets to overwrite)"
    }
}

# Rotate stack encryption through Pulumi, independently of application secrets.
if ($Environment -ne 'dev' -and 'PULUMI_CONFIG_PASSPHRASE' -notin $existingEnvSecrets) {
    Set-EnvSecretIfNeeded "PULUMI_CONFIG_PASSPHRASE" { New-RandomSecret 48 $alnum }
}
Set-EnvSecretIfNeeded "SQL_ADMIN_PASSWORD"       { "Ll!" + (New-RandomSecret 22 $alnum) + "9aZ" }
Set-EnvSecretIfNeeded "JWT_SIGNING_KEY"          { New-RandomSecret 64 $alnum }
Set-EnvSecretIfNeeded "BOOTSTRAP_ADMIN_EMAIL"    { $AdminEmail }
Set-EnvSecretIfNeeded "BOOTSTRAP_ADMIN_PASSWORD" { "Admin!" + (New-RandomSecret 18 $alnum) + "7bQ" }

if (-not [string]::IsNullOrWhiteSpace($AzureOpenAiResourceGroup) -and -not [string]::IsNullOrWhiteSpace($AzureOpenAiAccountName)) {
    Write-Host "    Connecting Azure OpenAI key from $AzureOpenAiResourceGroup/$AzureOpenAiAccountName..."
    $aiKey = az cognitiveservices account keys list -g $AzureOpenAiResourceGroup -n $AzureOpenAiAccountName --query "key1" -o tsv
    if (-not $aiKey) { throw "Failed to retrieve Azure OpenAI key." }
    $aiKey | gh secret set AZURE_OPENAI_API_KEY --env $Environment
    Write-Host "    Set secret [$Environment]: AZURE_OPENAI_API_KEY"
}

Write-Host ""
Write-Host "Bootstrap completed for environment '$Environment'!" -ForegroundColor Green
$source = if ($Environment -eq 'dev') { 'develop' } else { 'main or develop' }
Write-Host "Run the manual CD workflow from $source after checking the matching stack configuration." -ForegroundColor Green
