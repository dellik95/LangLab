---
name: add-migration
description: "Generates and reviews EF Core migrations for the owning .NET DbContext, including SQL Server schema changes and rollback. Міграції бази даних LangLab."
---

# Add an EF Core migration

Identify the changed entity, owning project, design-time factory, database provider, context, migrations directory and startup project. Check the local `dotnet-tools.json` manifest and restore tools if needed. Build the adjusted model first.

Example for LangLab’s Content module, from the repository root. Replace the name and select the actual module and context.

```sh
dotnet ef migrations add MigrationName --project src/backend/Modules/Content/LangLab.Content.Infrastructure --startup-project src/backend/LangLab.Api --context ContentDbContext --output-dir Persistence/Migrations
```

1. Compare the generated migration, designer and model snapshot. Verify the intended schema, keys, indexes, defaults, types and history table. Investigate unrelated changes and data loss. For a rename check that data survives. For a required column plan a compatible backfill.
2. Inspect `Up` and `Down`, provider SQL and the transition from the preceding migration. Prefer a forward correction for a migration already shared or applied. Account for older application versions during a rolling update.
3. Validate against an isolated development database where available. Apply to a named target only within the requested scope after checking which connection and context the tool will use. LangLab’s migrator may cover multiple modules. Report what was generated, what was applied and what was verified.
