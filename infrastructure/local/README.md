# LangLab desktop

The [Pulumi Docker project](../pulumi-docker) owns the local containers. Use PowerShell 7.4+, .NET 11, Pulumi 3 and a Docker engine running Linux containers. Run the following from the repository root.

## First use

Copy `.env.example` to `.env` only if you have no existing configuration. Set your own SQL, JWT, admin and speech credentials. Keep the SQL password consistent with any host connection strings. Environment files use one literal assignment per line, without variable expansion. Optional [integration secrets](secrets/README.md) stay in ignored files.

On Windows the first initialization generates a random passphrase protected for the current user with DPAPI. On other platforms set `PULUMI_CONFIG_PASSPHRASE_FILE` to a private file outside the repository. When supplying a passphrase explicitly, reuse the same provider every time. Back up the local state and its key securely.

```powershell
# Review the deployment of an empty machine, including the initial course import.
./infrastructure/local/up.ps1 -Initialize -Preview -ImportContent
./infrastructure/local/up.ps1 -ImportContent
```

## Existing volumes

Set `LANGLAB_EXISTING_VOLUME_PREFIX=langlab` in `.env` **before the first preview** to reuse the existing SQL, Redis, speech, TTS and Ollama volumes. They must all exist. Pulumi reads these volumes by name and does not own their deletion. Without this setting a fresh deployment creates protected volumes prefixed with `langlab-desktop`. Keep the selected volume policy stable. The launcher checks the current SQL mount before updating a desktop container.

1. Back up SQL Server and verify the backup. Retain the previous images and record the old containers and restart policies.
2. Run `./infrastructure/local/up.ps1 -Initialize -Preview`. Verify five volume reads and the expected service ports.
3. Disable automatic restart on the old containers and stop them. Only one SQL instance may use the data volume at a time.
4. Run `./infrastructure/local/up.ps1`. Existing content stays in place. Check readiness and the course catalog.
5. For rollback, stop the desktop containers and disable their restart policy before restarting the former services. Verify schema compatibility first. Preserve the volumes.

## Updates

```powershell
./infrastructure/local/up.ps1 -Preview
./infrastructure/local/up.ps1
docker ps --filter name=langlab-desktop-
Invoke-RestMethod http://localhost:5080/health/ready
```

The script selects the local filesystem backend under `~/.langlab/pulumi` only for this process. It leaves the global Pulumi login and other stacks alone. Preview builds local images, pulls missing dependencies and previews the resource changes. No containers start on preview. Use `-Initialize` again when installing dependencies in another checkout. Use `-EnvFile` to read a private settings file at a different location.

A normal update waits for service health, migrations and model setup. Course publication is opt-in with `-ImportContent`. Leaving it off after a seed removes the completed importer container only. The in-memory vector index warms up in the background after an app restart.

| Service | Default loopback endpoint |
| --- | --- |
| API + Angular | http://localhost:5080 |
| Mailpit | http://localhost:8025 and SMTP on 1025 |
| SQL Server | localhost,14333 |
| Redis | localhost:63799 |
| Azurite | http://127.0.0.1:10000 |
| Piper | http://localhost:5055 |
| Ollama | http://localhost:11434 |
