# LangLab desktop

The [Pulumi Docker project](../pulumi-docker) owns the local containers. Use PowerShell 7.4+, .NET 11, Pulumi 3 and a Docker engine running Linux containers. Run the following from the repository root.

## First use

Copy `.env.example` to `.env` only if you have no existing configuration. Keep only non-secret settings in `.env`, one literal assignment per line without variable expansion. The first initialization prompts for the four required secrets. Use the existing SQL password when adopting volumes. Configure standalone host processes separately using .NET User Secrets.

On Windows the first initialization generates a random passphrase protected for the current user with DPAPI. On other platforms set `PULUMI_CONFIG_PASSPHRASE_FILE` to a private file outside the repository. When supplying a passphrase explicitly, reuse the same provider every time. Back up the local state and its key securely.

```powershell
# Review the deployment of an empty machine, including the initial course import.
./deploy.ps1 desktop -Initialize -ImportContent
./deploy.ps1 desktop -Apply -ImportContent
```

## Desktop secrets

The `desktop` stack reads encrypted settings from `~/.langlab/pulumi/Pulumi.desktop.yaml` across checkouts. On Windows, `desktop.dpapi` in the same private directory holds the passphrase protected by your Windows profile. On other platforms protect the external passphrase file separately. Back up the entire state and your key before moving machines. Protect access to Docker as well. SQL, JWT, Piper and bootstrap credentials are passed to their containers as environment variables. Integration credentials are supplied under `/run/secrets` inside the app container.

```powershell
# Initialize missing required secrets with masked prompts, or list only configured names
./infrastructure/scripts/configure-local-secrets.ps1 -Initialize
./infrastructure/scripts/configure-local-secrets.ps1 -List

# Add or rotate a setting using a masked prompt
./infrastructure/scripts/configure-local-secrets.ps1 -Name googleOidcClientSecret
./infrastructure/scripts/configure-local-secrets.ps1 -Name azureOpenAiApiKey
./infrastructure/scripts/configure-local-secrets.ps1 -Name googleTranslationServiceAccountJson -FromFile "$HOME/google-translate-sa.json"

# Review and apply the update
./deploy.ps1 desktop
./deploy.ps1 desktop -Apply
```

| Scope | Pulumi keys |
| --- | --- |
| Required | `sqlSaPassword`, `jwtSigningKey`, `ttsApiKey`, `bootstrapAdminPassword` |
| Google OIDC | `googleOidcClientId`, `googleOidcClientSecret` |
| Google Translation | `googleTranslationProject`, `googleTranslationServiceAccountJson` |
| Azure Translation | `azureTranslationKey`, `azureTranslationRegion` |
| Stripe | `stripePublishableKey`, `stripeSecretKey`, `stripeWebhookSecret` |
| AI | `azureOpenAiApiKey`, `openAiApiKey`, `ollamaApiKey` |

Only the configured chat and embedding providers receive their AI keys. Use `-UseStripeCli` to capture a local signing secret or `-Name <key> -Remove` to remove an optional key. For Stripe Sandbox set `Billing__Provider=Stripe` in `.env` and configure matching test credentials. Updating a configuration value alone does not rotate existing database accounts.

## Existing volumes

Set `LANGLAB_EXISTING_VOLUME_PREFIX=langlab` in `.env` **before the first preview** to reuse the existing SQL, Redis, speech, and TTS volumes. They must all exist. Pulumi reads these volumes by name and does not own their deletion. Without this setting a fresh deployment creates protected volumes prefixed with `langlab-desktop`. Keep the selected volume policy stable. The launcher checks the current SQL mount before updating a desktop container.

1. Back up SQL Server and verify the backup. Retain the previous images and record the old containers and restart policies.
2. Run `./deploy.ps1 desktop -Initialize`. Verify four volume reads and the expected service ports.
3. Disable automatic restart on the old containers and stop them. Only one SQL instance may use the data volume at a time.
4. Run `./deploy.ps1 desktop -Apply`. Existing content stays in place. Check readiness and the course catalog.
5. For rollback, stop the desktop containers and disable their restart policy before restarting the former services. Verify schema compatibility first. Preserve the volumes.

## Updates

```powershell
./deploy.ps1 desktop
./deploy.ps1 desktop -Apply
docker ps --filter name=langlab-desktop-
Invoke-RestMethod http://localhost:5080/health/ready
```

The script selects the local filesystem backend under `~/.langlab/pulumi` only for this process. It leaves the global Pulumi login and other stacks alone. Preview builds local images, pulls missing dependencies and previews the resource changes. No containers start on preview. Use `-Initialize` again when installing dependencies in another checkout. Use `-EnvFile` to read a private settings file at a different location.

A normal update waits for service health, migrations and TTS voice setup. Local AI calls your host Ollama Desktop instance directly (`http://host.docker.internal:11434/v1`, no separate Ollama container is started). Course publication is opt-in with `-ImportContent`. Leaving it off after a seed removes the completed importer container only. The in-memory vector index warms up in the background after an app restart.

| Service | Default loopback endpoint |
| --- | --- |
| API + Angular | http://localhost:5080 |
| Mailpit | http://localhost:8025 and SMTP on 1025 |
| SQL Server | localhost,14333 |
| Redis | localhost:63799 |
| Azurite | http://127.0.0.1:10000 |
| Piper | http://localhost:5055 |
| Ollama (Host Desktop) | http://localhost:11434 |
