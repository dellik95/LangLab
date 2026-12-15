using System.Data.Common;
using LangLab.ArchitectureTests;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace LangLab.Api.Tests;

// Inspect the actual command after EF translation, including SQL built dynamically by repositories.
internal sealed class ModuleCommandGuard : DbCommandInterceptor
{
    public override DbCommand CommandInitialized(CommandEndEventData eventData, DbCommand result)
    {
        if (eventData.Context is { } db && db.Model.GetDefaultSchema() is { } schema)
            SchemaOwnership.CheckSql(result.CommandText, schema, db.GetType().Name);
        return result;
    }
}
