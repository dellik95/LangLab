#requires -Version 7.4
<#
.SYNOPSIS
    Creates the dev state key independently of the application stack.
    Run with the operator's Azure CLI login and the existing OIDC principal object ID.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$StateResourceGroup,
    [Parameter(Mandatory)][ValidatePattern('^[a-z][a-z0-9-]{1,22}[a-z0-9]$')][string]$VaultName,
    [Parameter(Mandatory)][guid]$ServicePrincipalObjectId
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$operator = az ad signed-in-user show --query id -o tsv
if (!$operator) { throw 'Sign in as the Azure operator first.' }
$group = az group show --name $StateResourceGroup -o json | ConvertFrom-Json
$vaultId = "$($group.id)/providers/Microsoft.KeyVault/vaults/$VaultName"
$keyName = 'pulumi-state'
$keyScope = "$vaultId/keys/$keyName"
$config = Get-Content -LiteralPath "$PSScriptRoot/../pulumi/Pulumi.dev.yaml" -Raw
$pinned = [regex]::Match($config, '(?m)^secretsprovider:\s*(\S+)').Groups[1].Value
$provider = "azurekeyvault://$VaultName.vault.azure.net/keys/$keyName"
if ($pinned -and $pinned -cnotmatch "^$([regex]::Escape($provider))/[0-9a-f]{32}$") {
    throw 'Unexpected provider in Pulumi.dev.yaml.'
}

function Grant-StateKeyAccess([string]$Principal, [string]$Type, [string]$Role, [string]$Scope) {
    $assigned = az role assignment list --scope $Scope --query "[?principalId=='$Principal' && roleDefinitionName=='$Role'].id" -o tsv
    if (!$assigned) {
        az role assignment create --role $Role --assignee-object-id $Principal --assignee-principal-type $Type --scope $Scope --query id -o tsv
    }
}

$vault = az keyvault list --resource-group $StateResourceGroup --query "[?name=='$VaultName'].id" -o tsv
if (!$vault) {
    if ($pinned) { throw 'The state vault is missing. Recover it instead of creating a replacement.' }
    az keyvault create --name $VaultName --resource-group $StateResourceGroup --location $group.location `
        --sku standard --enable-rbac-authorization true --tags project=LangLab purpose=pulumi-state environment=dev -o none
}
$details = az keyvault show --name $VaultName --resource-group $StateResourceGroup -o json | ConvertFrom-Json
if ($details.id -ne $vaultId -or !$details.properties.enableRbacAuthorization -or
    $details.tags.purpose -ne 'pulumi-state' -or $details.tags.environment -ne 'dev') {
    throw 'Expected a dedicated RBAC-enabled dev state vault.'
}

if (!$pinned) {
    # First use requires create access. Remove only the role granted by this invocation.
    $temporary = Grant-StateKeyAccess $operator User 'Key Vault Crypto Officer' $vaultId
    try {
        $deadline = [DateTime]::UtcNow.AddMinutes(5)
        do {
            # RBAC changes take time to reach the vault data plane.
            $PSNativeCommandUseErrorActionPreference = $false
            $keys = az keyvault key list --vault-name $VaultName --query '[].kid' -o tsv 2>$null
            $available = $LASTEXITCODE -eq 0
            $PSNativeCommandUseErrorActionPreference = $true
            if ($available) { break }
            if ([DateTime]::UtcNow -ge $deadline) { throw 'Key Vault access did not propagate.' }
            Start-Sleep -Seconds 10
        } while ($true)
        $keyUri = "https://$VaultName.vault.azure.net/keys/$keyName"
        if (!$keys -or !($keys | Where-Object { $_ -eq $keyUri -or $_.StartsWith("$keyUri/") })) {
            az keyvault key create --vault-name $VaultName --name $keyName --kty RSA --size 2048 --ops encrypt decrypt -o none
        }
        $kid = az keyvault key show --vault-name $VaultName --name $keyName --query key.kid -o tsv
        $pinned = $kid -replace '^https://','azurekeyvault://'
        if ($pinned -cnotmatch "^$([regex]::Escape($provider))/[0-9a-f]{32}$") { throw 'Unexpected Key Vault key ID.' }
    } finally {
        if ($temporary) { az role assignment delete --ids $temporary }
    }
}
Grant-StateKeyAccess $operator User 'Key Vault Crypto User' $keyScope | Out-Null
Grant-StateKeyAccess $ServicePrincipalObjectId ServicePrincipal 'Key Vault Crypto User' $keyScope | Out-Null
$key = az keyvault key show --id ($pinned -replace '^azurekeyvault:', 'https:') -o json | ConvertFrom-Json
if (!$key.attributes.enabled -or 'encrypt' -notin $key.key.keyOps -or 'decrypt' -notin $key.key.keyOps) {
    throw 'The pinned state key must be enabled for encryption and decryption.'
}
Write-Output $pinned
