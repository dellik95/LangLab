#requires -Version 7.4
<#
.SYNOPSIS
    Configures core GitHub Actions credentials and Pulumi stack secrets (Google OIDC, Stripe via Stripe CLI,
    Google Translation, optional Azure OpenAI key) for a LangLab environment.
.DESCRIPTION
    - Keeps only core CI/CD & migrator secrets in GitHub Actions (Azure OIDC, staging/prod passphrases,
      SQL_ADMIN_PASSWORD, JWT_SIGNING_KEY, BOOTSTRAP_ADMIN_*).
    - Stores environment integration secrets (Google OIDC, Stripe, Google Translation, Azure OpenAI API key)
      as encrypted Pulumi secrets in infrastructure/pulumi/Pulumi.<Environment>.yaml.
    - Uses Stripe CLI to provision/read the environment's webhook endpoint and write its signing secret
      directly into Pulumi secrets without printing it.
.EXAMPLE
    .\infrastructure\scripts\configure-deployment-secrets.ps1 -Environment dev
.EXAMPLE
    .\infrastructure\scripts\configure-deployment-secrets.ps1 -Environment dev -SkipGitHub -SkipGoogle
#>
[CmdletBinding()]
param(
    [ValidateSet('dev', 'staging', 'prod')]
    [string]$Environment = 'dev',
    [string]$Repository = 'dellik95/LangLab',
    [uri]$PublicAppUrl,
    [string]$StateResourceGroup = '',
    [string]$StateStorageAccount = '',
    [string]$StateContainer = '',
    [switch]$SkipGitHub,
    [switch]$SkipGoogle,
    [switch]$SkipStripe,
    [switch]$RecreateStripeWebhook,
    [switch]$GoogleTranslation,
    [switch]$AzureOpenAiApiKey,
    [switch]$Force
)
$ErrorActionPreference = 'Stop'

function Assert-Tool([string]$Name) {
    if (-not (Get-Command $Name -ErrorAction SilentlyContinue)) {
        throw "Не знайдено необхідний CLI-інструмент '$Name' у PATH."
    }
}

function Assert-Success([string]$Action) {
    if ($LASTEXITCODE -ne 0) { throw "$Action (код $LASTEXITCODE)." }
}

function Read-RequiredSecretPlain([string]$Prompt, [switch]$PreserveWhitespace) {
    do { $sec = Read-Host $Prompt -AsSecureString } until ($sec.Length -gt 0)
    try {
        $plain = [Net.NetworkCredential]::new('', $sec).Password
        if ($PreserveWhitespace) { return $plain }
        return $plain.Trim()
    } finally {
        $sec.Dispose()
    }
}

function Set-MissingGitHubSecret([string]$Name, [string[]]$Existing, [string[]]$Scope) {
    if ($Existing -contains $Name) { return }
    $plain = Read-RequiredSecretPlain "Введіть чинне значення GitHub secret $Name" -PreserveWhitespace
    $plain | gh secret set $Name --repo $Repository @Scope
    Assert-Success "Не вдалося зберегти GitHub secret $Name"
}

function Resolve-PublicAppUrl([uri]$CurrentUrl) {
    if ($CurrentUrl) { return $CurrentUrl }
    $appArgs = @('--resource-group', "rg-langlab-$Environment", '--name', "ca-langlab-$Environment-api")
    $url = (az containerapp show @appArgs --query "properties.template.containers[?name=='langlab-api'].env[] | [?name=='PublicApp__BaseUrl'].value | [0]" -o tsv 2>$null)
    Assert-Success 'Не вдалося прочитати PublicApp__BaseUrl. Увійдіть через az login або задайте -PublicAppUrl'
    if ($url) { $url = $url.Trim() }
    if (-not $url) {
        $fqdn = (az containerapp show @appArgs --query 'properties.configuration.ingress.fqdn' -o tsv)
        Assert-Success 'Не вдалося визначити домен Container App. Увійдіть через az login або задайте -PublicAppUrl'
        if ($fqdn) { $fqdn = $fqdn.Trim() }
        if (-not $fqdn) { throw 'Задайте -PublicAppUrl для цього середовища.' }
        $url = "https://$fqdn"
    }
    return [uri]$url
}

function Set-PulumiConfigPlain([string]$Key, [string]$Value) {
    pulumi config set --stack $Environment "langlab:$Key" $Value
    Assert-Success "Не вдалося зберегти Pulumi config langlab:$Key"
}

function Set-PulumiConfigSecret([string]$Key, [string]$Value) {
    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = (Get-Command pulumi).Source
    $psi.Arguments = "config set --secret --stack $Environment langlab:$Key"
    $psi.WorkingDirectory = (Get-Location).Path
    $psi.UseShellExecute = $false
    $psi.RedirectStandardInput = $true
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true
    $psi.StandardOutputEncoding = [System.Text.Encoding]::UTF8
    $psi.StandardErrorEncoding = [System.Text.Encoding]::UTF8

    $proc = [System.Diagnostics.Process]::Start($psi)
    try {
        $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
        $writer = New-Object System.IO.StreamWriter($proc.StandardInput.BaseStream, $utf8NoBom)
        $writer.Write($Value)
        $writer.Flush()
        $writer.Close()
        $stdout = $proc.StandardOutput.ReadToEnd()
        $stderr = $proc.StandardError.ReadToEnd()
        $proc.WaitForExit()
        if ($proc.ExitCode -ne 0) {
            throw "Не вдалося зберегти Pulumi secret langlab:$Key (код $($proc.ExitCode)): $stderr $stdout"
        }
    } finally {
        $proc.Dispose()
    }
}

Assert-Tool 'az'
Assert-Tool 'pulumi'
if (-not $SkipGitHub) { Assert-Tool 'gh' }

$legacyGoogleClientId = $null
$envArgs = @('--env', $Environment)

# 1. Core GitHub Actions secrets (only CI/CD OIDC, staging/prod passphrases, SQL/JWT/Bootstrap admin)
if (-not $SkipGitHub) {
    $repoSecrets = @(gh secret list --repo $Repository --json name --jq '.[].name')
    Assert-Success 'Не вдалося прочитати секрети репозиторію. Перевірте gh auth status'
    $envSecrets = @(gh secret list --repo $Repository @envArgs --json name --jq '.[].name')
    Assert-Success "Не вдалося прочитати секрети середовища $Environment"
    $envVars = @(gh variable list --repo $Repository @envArgs --json name --jq '.[].name')
    Assert-Success "Не вдалося прочитати змінні середовища $Environment"
    Write-Host "GitHub: $Repository / $Environment" -ForegroundColor Cyan

    foreach ($name in 'AZURE_CLIENT_ID', 'AZURE_TENANT_ID', 'AZURE_SUBSCRIPTION_ID') {
        Set-MissingGitHubSecret $name $repoSecrets @()
    }
    if ($Environment -ne 'dev') {
        Set-MissingGitHubSecret 'PULUMI_CONFIG_PASSPHRASE' $envSecrets $envArgs
    }
    foreach ($name in 'SQL_ADMIN_PASSWORD', 'JWT_SIGNING_KEY', 'BOOTSTRAP_ADMIN_EMAIL', 'BOOTSTRAP_ADMIN_PASSWORD') {
        Set-MissingGitHubSecret $name $envSecrets $envArgs
    }

    if ($envVars -contains 'GOOGLE_OIDC_CLIENT_ID') {
        $legacyGoogleClientId = (gh variable get GOOGLE_OIDC_CLIENT_ID --repo $Repository @envArgs 2>$null)
        if ($legacyGoogleClientId) { $legacyGoogleClientId = $legacyGoogleClientId.Trim() }
    }

    $legacyNames = @('GOOGLE_OIDC_CLIENT_ID', 'GOOGLE_OIDC_CLIENT_SECRET', 'GOOGLE_TRANSLATION_PROJECT', 'GOOGLE_TRANSLATION_SERVICE_ACCOUNT_JSON')
    $foundLegacy = @($legacyNames | Where-Object { ($envVars -contains $_) -or ($envSecrets -contains $_) })
    if ($foundLegacy.Count -gt 0) {
        Write-Host "Примітка: у GitHub environment '$Environment' знайдено застарілі записи ($($foundLegacy -join ', ')). Після перенесення в Pulumi.<env>.yaml їх можна видалити з GitHub." -ForegroundColor Yellow
    }
}

# Resolve Pulumi state backend parameters (from GitHub repo vars or defaults)
if ([string]::IsNullOrWhiteSpace($StateResourceGroup)) {
    if (Get-Command gh -ErrorAction SilentlyContinue) {
        $StateResourceGroup = (gh variable get PULUMI_STATE_RG --repo $Repository 2>$null)
    }
    if ([string]::IsNullOrWhiteSpace($StateResourceGroup)) { $StateResourceGroup = 'rg-langlab-pulumi-state' } else { $StateResourceGroup = $StateResourceGroup.Trim() }
}
if ([string]::IsNullOrWhiteSpace($StateStorageAccount)) {
    if (Get-Command gh -ErrorAction SilentlyContinue) {
        $StateStorageAccount = (gh variable get PULUMI_STATE_STORAGE_ACCOUNT --repo $Repository 2>$null)
    }
    if ([string]::IsNullOrWhiteSpace($StateStorageAccount)) { $StateStorageAccount = 'stlanglabpulumistate' } else { $StateStorageAccount = $StateStorageAccount.Trim() }
}
if ([string]::IsNullOrWhiteSpace($StateContainer)) {
    if (Get-Command gh -ErrorAction SilentlyContinue) {
        $StateContainer = (gh variable get PULUMI_STATE_CONTAINER --repo $Repository 2>$null)
    }
    if ([string]::IsNullOrWhiteSpace($StateContainer)) { $StateContainer = 'pulumi-state' } else { $StateContainer = $StateContainer.Trim() }
}

$pulumiDir = Join-Path (Split-Path $PSScriptRoot -Parent) 'pulumi'
if (-not (Test-Path (Join-Path $pulumiDir 'Pulumi.yaml'))) {
    throw "Не знайдено Pulumi.yaml у '$pulumiDir'."
}

$prevBackend = $env:PULUMI_BACKEND_URL
$prevCredential = $env:AZURE_TOKEN_CREDENTIALS
$prevPassphrase = $env:PULUMI_CONFIG_PASSPHRASE
$prevPassphraseFile = $env:PULUMI_CONFIG_PASSPHRASE_FILE
$hadStorageKey = Test-Path Env:AZURE_STORAGE_KEY
$prevStorageKey = $env:AZURE_STORAGE_KEY
$hadStorageAccount = Test-Path Env:AZURE_STORAGE_ACCOUNT
$prevStorageAccount = $env:AZURE_STORAGE_ACCOUNT

Push-Location $pulumiDir
try {
    Write-Host "Підключення до Pulumi backend azblob://${StateContainer}?storage_account=${StateStorageAccount} (stack: $Environment)..." -ForegroundColor Cyan
    $storageKey = (az storage account keys list --resource-group $StateResourceGroup --account-name $StateStorageAccount --query '[0].value' -o tsv)
    Assert-Success "Не вдалося отримати ключ Storage Account '$StateStorageAccount'. Перевірте az login"
    $env:AZURE_STORAGE_ACCOUNT = $StateStorageAccount
    $env:AZURE_STORAGE_KEY = $storageKey.Trim()

    $env:PULUMI_BACKEND_URL = "azblob://${StateContainer}?storage_account=${StateStorageAccount}"
    if ($Environment -eq 'dev') {
        $env:PULUMI_CONFIG_PASSPHRASE = $null
        $env:PULUMI_CONFIG_PASSPHRASE_FILE = $null
        $env:AZURE_TOKEN_CREDENTIALS = 'AzureCLICredential'
        & "$PSScriptRoot/assert-dev-stack.ps1"
    } else {
        if (!$env:PULUMI_CONFIG_PASSPHRASE -and !$env:PULUMI_CONFIG_PASSPHRASE_FILE) {
            $env:PULUMI_CONFIG_PASSPHRASE = Read-RequiredSecretPlain "Введіть PULUMI_CONFIG_PASSPHRASE для стеку $Environment" -PreserveWhitespace
        }
        pulumi stack select $Environment --create --non-interactive | Out-Null
        Assert-Success "Не вдалося обрати стек Pulumi '$Environment'"
    }

    $existingPulumiConfig = @{}
    $cfgJson = pulumi config --json --stack $Environment 2>$null | Out-String
    Assert-Success "Не вдалося прочитати конфігурацію стека $Environment"
    if (![string]::IsNullOrWhiteSpace($cfgJson)) {
        $cfgObj = $cfgJson | ConvertFrom-Json
        foreach ($prop in $cfgObj.PSObject.Properties) {
            $existingPulumiConfig[$prop.Name] = $true
        }
    }

    if ($SkipGoogle -and $SkipStripe -and !$GoogleTranslation -and !$AzureOpenAiApiKey) {
        Write-Host "Конфігурацію стека $Environment прочитано без змін." -ForegroundColor Green
        return
    }

    $needsPublicUrl = (-not $SkipGoogle) -or (-not $SkipStripe)
    $baseUrl = $null
    if ($needsPublicUrl) {
        $PublicAppUrl = Resolve-PublicAppUrl $PublicAppUrl
        $baseUrl = $PublicAppUrl.AbsoluteUri.TrimEnd('/')
    }

    # 2. Google OIDC -> Pulumi config & secret
    if (-not $SkipGoogle) {
        $hasClientId = $existingPulumiConfig.ContainsKey('langlab:googleOidcClientId')
        $hasClientSecret = $existingPulumiConfig.ContainsKey('langlab:googleOidcClientSecret')
        if ($Force -or -not $hasClientId -or -not $hasClientSecret) {
            Write-Host ''
            Write-Host '==> Google OIDC (Pulumi stack config)' -ForegroundColor Cyan
            Write-Host 'Google Auth Platform > Clients > Web application: https://console.cloud.google.com/auth/clients'
            Write-Host "Authorized redirect URI: $baseUrl/api/auth/oidc/google/callback" -ForegroundColor Cyan

            if ($Force -or -not $hasClientId) {
                $clientId = $null
                if ($legacyGoogleClientId) {
                    $inputId = (Read-Host "Google Client ID [Enter для наявного: $legacyGoogleClientId]").Trim()
                    $clientId = if ([string]::IsNullOrWhiteSpace($inputId)) { $legacyGoogleClientId } else { $inputId }
                }
                while ($clientId -notmatch '^[a-zA-Z0-9_-]+\.apps\.googleusercontent\.com$') {
                    $clientId = (Read-Host 'Google Client ID (*.apps.googleusercontent.com)').Trim()
                }
                Set-PulumiConfigPlain 'googleOidcClientId' $clientId
                Write-Host '    Збережено langlab:googleOidcClientId' -ForegroundColor Green
            }

            if ($Force -or -not $hasClientSecret) {
                $googleSecret = Read-RequiredSecretPlain 'Введіть Google OIDC Client Secret'
                Set-PulumiConfigSecret 'googleOidcClientSecret' $googleSecret
                Write-Host '    Збережено secret langlab:googleOidcClientSecret' -ForegroundColor Green
            }
        } else {
            Write-Host 'Google OIDC вже налаштовано у Pulumi (додайте -Force для перезапису).' -ForegroundColor DarkGray
        }
    }

    # 3. Stripe -> Pulumi secrets (using Stripe CLI for webhook provisioning)
    if (-not $SkipStripe) {
        $hasStripeKey = $existingPulumiConfig.ContainsKey('langlab:stripeSecretKey')
        $hasStripeWebhook = $existingPulumiConfig.ContainsKey('langlab:stripeWebhookSecret')
        if ($Force -or $RecreateStripeWebhook -or -not $hasStripeKey -or -not $hasStripeWebhook) {
            Write-Host ''
            Write-Host '==> Stripe Billing (Pulumi stack secrets + Stripe CLI)' -ForegroundColor Cyan
            $webhookUrl = "$baseUrl/api/billing/webhooks/stripe"
            $isProd = ($Environment -eq 'prod')
            $stripeModeArgs = if ($isProd) { @('--live') } else { @() }
            $stripeKeysUrl = if ($isProd) { 'https://dashboard.stripe.com/apikeys' } else { 'https://dashboard.stripe.com/test/apikeys' }

            if ($Force -or $RecreateStripeWebhook -or -not $hasStripeWebhook) {
                $webhookSecret = $null
                $hasStripeCli = [bool](Get-Command stripe -ErrorAction SilentlyContinue)
                if ($hasStripeCli) {
                    $whoamiOut = stripe whoami 2>&1
                    if ($LASTEXITCODE -eq 0) {
                        Write-Host 'Stripe CLI авторизовано:' -ForegroundColor DarkGray
                        $whoamiOut | Select-Object -First 3 | ForEach-Object { Write-Host "    $_" -ForegroundColor DarkGray }

                        $listJson = stripe webhook_endpoints list @stripeModeArgs 2>$null | Out-String
                        Assert-Success 'Не вдалося отримати список Stripe webhook endpoints через Stripe CLI'
                        $endpoints = ($listJson | ConvertFrom-Json).data
                        $matching = @($endpoints | Where-Object { $_.url -eq $webhookUrl })

                        if ($matching.Count -gt 0 -and $RecreateStripeWebhook) {
                            foreach ($ep in $matching) {
                                Write-Host "    Видалення попереднього Stripe webhook $($ep.id)..." -ForegroundColor Yellow
                                stripe webhook_endpoints delete $ep.id @stripeModeArgs --confirm 2>$null | Out-Null
                                Assert-Success "Не вдалося видалити Stripe webhook $($ep.id)"
                            }
                            $matching = @()
                        }

                        if ($matching.Count -eq 0) {
                            Write-Host "    Створення Stripe webhook endpoint: $webhookUrl" -ForegroundColor Cyan
                            $createArgs = @(
                                'webhook_endpoints', 'create',
                                '--url', $webhookUrl,
                                '--description', "LangLab $Environment",
                                '--enabled-events', 'checkout.session.completed',
                                '--enabled-events', 'checkout.session.async_payment_succeeded',
                                '--enabled-events', 'invoice.paid',
                                '--enabled-events', 'customer.subscription.updated',
                                '--enabled-events', 'invoice.payment_failed',
                                '--enabled-events', 'customer.subscription.deleted',
                                '--enabled-events', 'charge.refunded',
                                '--confirm'
                            ) + $stripeModeArgs
                            $createdJson = stripe @createArgs 2>$null | Out-String
                            Assert-Success 'Не вдалося створити Stripe webhook endpoint через Stripe CLI'
                            $created = $createdJson | ConvertFrom-Json
                            if (-not $created.secret) {
                                throw 'Stripe CLI не повернув signing secret (whsec_...) для нового webhook endpoint.'
                            }
                            $webhookSecret = $created.secret.Trim()
                            Write-Host "    Створено Stripe webhook $($created.id)" -ForegroundColor Green
                        } else {
                            Write-Host "    Webhook endpoint для $webhookUrl вже існує у Stripe ($($matching[0].id))." -ForegroundColor Yellow
                            Write-Host '    Stripe показує signing secret лише при створенні: введіть наявний whsec_... або запустіть скрипт із -RecreateStripeWebhook.' -ForegroundColor Yellow
                        }
                    } else {
                        Write-Host 'Stripe CLI не авторизовано (виконайте `stripe login` або введіть whsec_... вручну).' -ForegroundColor Yellow
                    }
                } else {
                    Write-Host 'Stripe CLI не встановлено; введіть Stripe Webhook Signing Secret вручну.' -ForegroundColor Yellow
                }

                if (-not $webhookSecret) {
                    do {
                        $webhookSecret = Read-RequiredSecretPlain "Введіть Stripe Webhook Signing Secret для $webhookUrl (whsec_...)"
                    } until ($webhookSecret -match '^whsec_')
                }

                Set-PulumiConfigSecret 'stripeWebhookSecret' $webhookSecret
                Write-Host '    Збережено secret langlab:stripeWebhookSecret' -ForegroundColor Green
            }

            if ($Force -or -not $hasStripeKey) {
                Write-Host "Stripe API Keys: $stripeKeysUrl" -ForegroundColor Cyan
                Write-Host 'Stripe CLI використовує тимчасову OAuth-сесію і не експортує постійні API-ключі — скопіюйте Secret/Restricted ключ із Stripe Dashboard.' -ForegroundColor DarkGray
                $keyPattern = if ($isProd) { '^(sk|rk)_live_' } else { '^(sk|rk)_test_' }
                $keyHint = if ($isProd) { 'sk_live_... або rk_live_...' } else { 'sk_test_... або rk_test_...' }
                do {
                    $stripeKey = Read-RequiredSecretPlain "Введіть Stripe Secret Key ($keyHint)"
                } until ($stripeKey -match $keyPattern)

                Set-PulumiConfigSecret 'stripeSecretKey' $stripeKey
                Write-Host '    Збережено secret langlab:stripeSecretKey' -ForegroundColor Green
            }
        } else {
            Write-Host 'Stripe вже налаштовано у Pulumi (додайте -Force або -RecreateStripeWebhook для перезапису).' -ForegroundColor DarkGray
        }
    }

    # 4. Optional Google Translation -> Pulumi config & secret
    if ($GoogleTranslation) {
        if ($Force -or -not $existingPulumiConfig.ContainsKey('langlab:googleTranslationProject')) {
            do { $projectId = (Read-Host 'Google Cloud Translation project ID').Trim() } until ($projectId)
            Set-PulumiConfigPlain 'googleTranslationProject' $projectId
            Write-Host '    Збережено langlab:googleTranslationProject' -ForegroundColor Green
        }
        if ($Force -or -not $existingPulumiConfig.ContainsKey('langlab:googleTranslationServiceAccountJson')) {
            $path = (Read-Host 'Шлях до JSON-файлу сервісного акаунта Google Translation').Trim('"')
            $credential = Get-Content -LiteralPath $path -Raw | ConvertFrom-Json -ErrorAction SilentlyContinue
            if ($credential.type -ne 'service_account' -or -not $credential.private_key -or -not $credential.client_email) {
                throw 'Потрібен JSON сервісного акаунта Google Translation.'
            }
            Set-PulumiConfigSecret 'googleTranslationServiceAccountJson' ($credential | ConvertTo-Json -Compress)
            Write-Host '    Збережено secret langlab:googleTranslationServiceAccountJson' -ForegroundColor Green
        }
    }

    # 5. Optional Azure OpenAI API Key -> Pulumi secret
    if ($AzureOpenAiApiKey) {
        if ($Force -or -not $existingPulumiConfig.ContainsKey('langlab:azureOpenAiApiKey')) {
            $openAiKey = Read-RequiredSecretPlain 'Введіть Azure OpenAI API Key'
            Set-PulumiConfigSecret 'azureOpenAiApiKey' $openAiKey
            Write-Host '    Збережено secret langlab:azureOpenAiApiKey' -ForegroundColor Green
        }
    }

    Write-Host ''
    Write-Host "Секрети для $Environment налаштовано у infrastructure/pulumi/Pulumi.$Environment.yaml." -ForegroundColor Green
    Write-Host "Закомітьте оновлений infrastructure/pulumi/Pulumi.$Environment.yaml (усі секрети зашифровані Pulumi) і запустіть CD workflow." -ForegroundColor Cyan
} finally {
    Pop-Location
    $env:PULUMI_BACKEND_URL = $prevBackend
    $env:AZURE_TOKEN_CREDENTIALS = $prevCredential
    $env:PULUMI_CONFIG_PASSPHRASE = $prevPassphrase
    $env:PULUMI_CONFIG_PASSPHRASE_FILE = $prevPassphraseFile
    if ($hadStorageKey) { $env:AZURE_STORAGE_KEY = $prevStorageKey } else { Remove-Item Env:AZURE_STORAGE_KEY -ErrorAction SilentlyContinue }
    if ($hadStorageAccount) { $env:AZURE_STORAGE_ACCOUNT = $prevStorageAccount } else { Remove-Item Env:AZURE_STORAGE_ACCOUNT -ErrorAction SilentlyContinue }
}
