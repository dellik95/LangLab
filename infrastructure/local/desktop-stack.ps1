# Shared by deployment and secret management. Scope the backend and passphrase to this invocation.
$stripeCliImage = 'stripe/stripe-cli:v1.30.0'

function Invoke-DesktopStack([scriptblock] $Run, [switch] $Create) {
    $stack = 'desktop'
    $state = Join-Path $HOME '.langlab/pulumi'
    $file = Join-Path $state 'Pulumi.desktop.yaml'
    $backend = [Environment]::GetEnvironmentVariable('PULUMI_BACKEND_URL')
    $passphrase = [Environment]::GetEnvironmentVariable('PULUMI_CONFIG_PASSPHRASE')
    Push-Location -LiteralPath "$PSScriptRoot/../pulumi-docker"
    try {
        if ($Create) { [void][IO.Directory]::CreateDirectory($state) }
        if (!(Test-Path -LiteralPath $state)) { throw 'Use -Initialize for the first desktop deployment.' }
        $env:PULUMI_BACKEND_URL = [Uri]::new($state).AbsoluteUri
        if (!$env:PULUMI_CONFIG_PASSPHRASE_FILE -and !$passphrase) {
            if (!$IsWindows) { throw 'Set PULUMI_CONFIG_PASSPHRASE_FILE to a private file outside this repository.' }
            $key = Join-Path $state 'desktop.dpapi'
            if ($Create -and !(Test-Path -LiteralPath $key)) {
                if ((Test-Path $file) -or (Test-Path "$state/.pulumi/stacks/langlab-local-docker/desktop.json")) {
                    throw 'The state already exists. Restore its original passphrase.'
                }
                $random = [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
                ConvertTo-SecureString $random -AsPlainText -Force | ConvertFrom-SecureString | Set-Content -LiteralPath $key -NoNewline
            }
            $secure = Get-Content -LiteralPath $key -Raw | ConvertTo-SecureString
            $env:PULUMI_CONFIG_PASSPHRASE = [Net.NetworkCredential]::new('', $secure).Password
        }
        if ($Create) {
            pulumi stack select $stack --create --non-interactive
            if (!(Test-Path -LiteralPath $file) -and (Test-Path -LiteralPath 'Pulumi.desktop.yaml')) {
                Copy-Item -LiteralPath 'Pulumi.desktop.yaml' -Destination $file
            }
        }
        $options = @('--stack', $stack, '--config-file', $file, '--non-interactive')
        $required = @('sqlSaPassword','jwtSigningKey','ttsApiKey','bootstrapAdminPassword')
        $entries = pulumi config @options --json | ConvertFrom-Json -AsHashtable
        $configured = foreach ($entry in $entries.GetEnumerator()) {
            if (!$entry.Value.secret) { throw "Plaintext desktop setting $($entry.Key) is not allowed. Encrypt it with Pulumi." }
            ($entry.Key -split ':',2)[1]
        }
        & $Run
    } finally {
        $env:PULUMI_CONFIG_PASSPHRASE = $passphrase
        $env:PULUMI_BACKEND_URL = $backend
        Pop-Location
    }
}
