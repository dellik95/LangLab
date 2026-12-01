using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Infrastructure.Persistence;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

const int ExitSuccess = 0;
const int ExitFailure = 1;
const string ConnectionEnvVar = "ConnectionStrings__DefaultConnection";
const string LegacyConnectionEnvVar = "LANGLAB_CONNECTION_STRING";

var connectionString = args.FirstOrDefault(a => !a.StartsWith("--", StringComparison.Ordinal))
    ?? Environment.GetEnvironmentVariable(ConnectionEnvVar)
    ?? Environment.GetEnvironmentVariable(LegacyConnectionEnvVar);

if (string.IsNullOrWhiteSpace(connectionString))
{
    Console.Error.WriteLine($"Missing SQL Server connection string. Set {ConnectionEnvVar} or pass it as the first argument.");
    return ExitFailure;
}

try
{
    Console.WriteLine("Applying Identity module migrations...");
    var identityOptions = new DbContextOptionsBuilder<IdentityDbContext>()
        .UseSqlServer(connectionString, sql =>
            sql.MigrationsHistoryTable(IdentitySchema.MigrationsHistoryTable, IdentitySchema.Name))
        .Options;

    await using (var identityDb = new IdentityDbContext(identityOptions))
    {
        await identityDb.Database.MigrateAsync();
    }

    Console.WriteLine("Applying Content module migrations...");
    var contentOptions = new DbContextOptionsBuilder<ContentDbContext>()
        .UseSqlServer(connectionString, sql =>
            sql.MigrationsHistoryTable(ContentSchema.MigrationsHistoryTable, ContentSchema.Name))
        .Options;

    await using (var contentDb = new ContentDbContext(contentOptions))
    {
        await contentDb.Database.MigrateAsync();
    }

    Console.WriteLine("All module migrations applied successfully.");
    return ExitSuccess;
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Migration failed: {ex.Message}");
    return ExitFailure;
}
