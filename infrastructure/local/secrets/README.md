# Local Docker Compose Secrets (Gitignored)

Real secret files placed in this directory are mounted read-only into `langlab-app` at `/run/secrets/` and loaded automatically by `AddDockerSecrets()` in `LangLab.Api` (trailing newlines trimmed; empty 0-byte files are safely ignored).

## Expected Secret Filenames

| File | ASP.NET Core Config Key | Service |
| --- | --- | --- |
| `Oidc__Google__ClientId` | `Oidc:Google:ClientId` | Google OAuth Sign-In |
| `Oidc__Google__ClientSecret` | `Oidc:Google:ClientSecret` | Google OAuth Sign-In |
| `AI__AzureAI__ApiKey` | `AI:AzureAI:ApiKey` | AzureAI |
| `AI__OpenAI__ApiKey` | `AI:OpenAI:ApiKey` | OpenAI |
| `AI__Ollama__ApiKey` | `AI:Ollama:ApiKey` | Ollama |
| `Translation__Google__Project` | `Translation:Google:Project` | Google Cloud Translation |
| `Translation__Google__ServiceAccountJson` | `Translation:Google:ServiceAccountJson` | Google Cloud Translation |
| `Billing__Stripe__PublishableKey` | `Billing:Stripe:PublishableKey` | Stripe Embedded Checkout (optional public key) |
| `Billing__Stripe__SecretKey` | `Billing:Stripe:SecretKey` | Stripe Billing API |
| `Billing__Stripe__WebhookSecret` | `Billing:Stripe:WebhookSecret` | Stripe Webhook Verification |

## Populate Automatically (Recommended)

Run the helper script from the repository root to initialize placeholders and/or set real secrets for **both** Docker Compose and Pulumi Docker simultaneously:

```powershell
# Initialize empty placeholders (required once before first `docker compose --profile full up`)
./infrastructure/scripts/configure-local-secrets.ps1 -InitOnly

# Configure real Google & Stripe local test secrets (supports Stripe CLI webhook auto-secret)
./infrastructure/scripts/configure-local-secrets.ps1 `
  -GoogleClientId "your-client-id.apps.googleusercontent.com" `
  -GoogleClientSecret "GOCSPX-..." `
  -StripeSecretKey "sk_test_..." `
  -StripePublishableKey "pk_test_..." `
  -UseStripeCli
```

> **Security:** Every file in this folder (except `README.md` and `.gitkeep`) is ignored by `.gitignore`. Never commit real credentials.
