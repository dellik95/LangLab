#requires -Version 7.4
# Fail before writing configuration if this checkout and the existing checkpoint disagree.
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
Push-Location -LiteralPath "$PSScriptRoot/../pulumi"
try {
    $yaml = Get-Content -LiteralPath 'Pulumi.dev.yaml' -Raw
    $provider = [regex]::Match($yaml, '(?m)^secretsprovider: +(\S+)').Groups[1].Value
    if ($provider -cnotmatch '^azurekeyvault://[a-z0-9-]+\.vault\.azure\.net/keys/pulumi-state/[0-9a-f]{32}$' -or
        $yaml -notmatch '(?m)^encryptedkey: +\S+' -or $yaml -match '(?m)^encryptionsalt:') {
        throw 'Expected a versioned Azure Key Vault provider in Pulumi.dev.yaml.'
    }

    $checkpoint = pulumi stack export --stack dev --non-interactive | ConvertFrom-Json -AsHashtable
    $manager = $checkpoint.deployment.secrets_providers
    if ($manager.type -cne 'cloud' -or $manager.state.url -cne $provider) {
        throw 'Dev state and configuration use different secrets providers. Check the backend and Git revision.'
    }
} finally {
    Pop-Location
}
