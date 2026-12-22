# Pulumi for Docker

Use the [desktop deployment entry point](../local/README.md) from the repository root. It selects the local `desktop` stack, resolves Docker image IDs and loads public settings from the ignored environment file and encrypted credentials from the per-user Pulumi stack configuration.

The .NET project manages a private bridge, protected or externally owned volumes, health checks, setup jobs and the unified application. Container replacement follows immutable image IDs. Secret inputs are marked for Pulumi encryption. The [Azure project](../pulumi) has its own state and deployment process.

To compile without changing any infrastructure, run `pwsh -File infrastructure/ci/run.ps1 -Job infrastructure`.
