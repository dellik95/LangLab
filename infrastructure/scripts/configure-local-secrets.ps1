#requires -Version 7.4
[CmdletBinding(DefaultParameterSetName='Set')]
param(
    [Parameter(Mandatory, ParameterSetName='Initialize')][switch] $Initialize,
    [Parameter(Mandatory, ParameterSetName='List')][switch] $List,
    [Parameter(Mandatory, ParameterSetName='Stripe')][switch] $UseStripeCli,
    [Parameter(Mandatory, ParameterSetName='Set')]
    [ValidateSet('sqlSaPassword','jwtSigningKey','ttsApiKey','bootstrapAdminPassword',
        'googleOidcClientId','googleOidcClientSecret','googleTranslationProject','googleTranslationServiceAccountJson',
        'azureTranslationKey','azureTranslationRegion',
        'stripePublishableKey','stripeSecretKey','stripeWebhookSecret','azureOpenAiApiKey','openAiApiKey','ollamaApiKey', IgnoreCase=$false)]
    [string] $Name,
    [Parameter(ParameterSetName='Set')][string] $FromFile,
    [Parameter(ParameterSetName='Set')][switch] $Remove
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
. "$PSScriptRoot/../local/desktop-stack.ps1"

function Save-DesktopSecret([string] $Key, [string] $Value) {
    if ([string]::IsNullOrWhiteSpace($Value)) { throw "Empty value for $Key" }
    $Value.Trim() | pulumi config set $Key --secret @options | Out-Null
    Write-Host "Encrypted $Key"
}

function Read-DesktopSecret([string] $Key) {
    $value = Read-Host "Enter $Key" -AsSecureString
    Save-DesktopSecret $Key ([Net.NetworkCredential]::new('', $value).Password)
}

if ($FromFile) { $FromFile = (Resolve-Path -LiteralPath $FromFile).Path }
Invoke-DesktopStack -Create:$Initialize -Run {
    if ($List) { $configured | Sort-Object; return }
    if ($Initialize) {
        foreach ($key in $required) {
            if ($key -notin $configured) { Read-DesktopSecret $key }
        }
    } elseif ($UseStripeCli) {
        $key = pulumi config get stripeSecretKey @options
        if ($key -cnotmatch '^(sk|rk)_test_\S+$') { throw 'The listener requires a Stripe Sandbox API key.' }
        # Pass the key via stdin only. Capture the signing secret directly into Pulumi.
        $command = 'export STRIPE_API_KEY="$(tr -d "\\r\\n")" && exec stripe listen --device-name langlab-desktop --print-secret'
        $value = ($key | docker run --rm -i --entrypoint /bin/sh $stripeCliImage -ec $command | Out-String).Trim()
        if ($value -notmatch '^whsec_\S+$') { throw 'Stripe CLI did not return a webhook signing secret.' }
        Save-DesktopSecret stripeWebhookSecret $value
    } elseif ($Remove) {
        if ($Name -in $required) { throw "Cannot remove required desktop setting $Name." }
        pulumi config rm $Name @options
    } elseif ($FromFile) {
        Save-DesktopSecret $Name ([IO.File]::ReadAllText($FromFile))
    } else {
        Read-DesktopSecret $Name
    }
}
