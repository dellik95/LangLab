using System.Text.RegularExpressions;
using LangLab.Ai.Domain.Constants;
using LangLab.Billing.Domain.Constants;
using LangLab.Community.Domain.Constants;
using LangLab.Content.Domain.Constants;
using LangLab.Identity.Domain.Constants;
using LangLab.Knowledge.Domain.Constants;
using LangLab.Notifications.Domain.Constants;
using LangLab.Placement.Domain.Constants;
using LangLab.Speech.Domain.Constants;
using LangLab.Translation.Domain.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Xunit;

namespace LangLab.ArchitectureTests;

internal static class SchemaOwnership
{
    internal static readonly string[] Modules =
    [
        AiSchema.Name,
        BillingSchema.Name,
        CommunitySchema.Name,
        ContentSchema.Name,
        IdentitySchema.Name,
        KnowledgeSchema.Name,
        NotificationsSchema.Name,
        PlacementSchema.Name,
        SpeechSchema.Name,
        TranslationSchema.Name
    ];

    // Inspect operations in both directions. The current model alone cannot detect an old cross-schema write.
    internal static void VerifyMigrationHistory(DbContext context, string owner)
    {
        var history = context.GetService<IMigrationsAssembly>();
        Assert.NotEmpty(history.Migrations);
        foreach (var (id, definition) in history.Migrations)
        {
            var migration = history.CreateMigration(definition, context.Database.ProviderName!);
            foreach (var operation in migration.UpOperations.Concat(migration.DownOperations))
            {
                foreach (var schema in ReferencedSchemas(operation))
                    Assert.True(schema == owner, $"{id}: {operation.GetType().Name} references {schema}, expected {owner}.");
                if (operation is SqlOperation raw) CheckSql(raw.Sql, owner, id);
            }
        }
    }

    internal static IEnumerable<string> ReferencedSchemas(MigrationOperation operation)
    {
        if (operation is EnsureSchemaOperation creation) yield return creation.Name;
        if (operation is DropSchemaOperation deletion) yield return deletion.Name;
        foreach (var property in operation.GetType().GetProperties())
        {
            if (property.Name is not ("Schema" or "PrincipalSchema" or "NewSchema")) continue;
            if (property.GetValue(operation) is string schema) yield return schema;
            else if (property.Name == "Schema") yield return "<implicit schema>";
        }
        if (operation is CreateTableOperation table)
        {
            foreach (var key in table.ForeignKeys)
                foreach (var schema in ReferencedSchemas(key)) yield return schema;
        }
    }

    // Literal SQL, including dynamic SQL stored in a migration, may bypass the EF model.
    private static readonly Regex QualifiedObject = new(
        """(?ix) (?: \b(?:from|join|update|into|merge|references|table|view|exec|execute|sequence|for|truncate|delete|using|on)\s+ | (?<=\[) ) (?: \[ | " )? (?<schema>[a-z_]+) (?: \] | " )? \s* \. \s* (?:\[ | " | [a-z_]) """,
        RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    internal static IEnumerable<string> ForeignSchemas(string sql, string owner) =>
        QualifiedObject.Matches(sql).Select(m => m.Groups["schema"].Value.ToLowerInvariant())
            .Where(s => s != owner && (Modules.Contains(s) || s == "dbo")).Distinct();

    internal static void CheckSql(string sql, string owner, string origin)
    {
        foreach (var schema in ForeignSchemas(sql, owner))
            Assert.Fail($"{origin}: {owner} SQL references {schema}. Use the owning module's contract.");
    }
}
