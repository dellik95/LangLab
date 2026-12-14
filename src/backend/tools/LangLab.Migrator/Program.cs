using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Infrastructure.Persistence;
using LangLab.Billing.Domain.Constants;
using LangLab.Billing.Infrastructure.Persistence;
using LangLab.BuildingBlocks.Infrastructure.Runtime;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Infrastructure.Persistence;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Infrastructure.Bootstrap;
using LangLab.Identity.Infrastructure.Persistence;
using LangLab.Identity.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;

const int ExitSuccess = 0;
const int ExitFailure = 1;
const string ConnectionEnvVar = "ConnectionStrings__DefaultConnection";
const string LegacyConnectionEnvVar = "LANGLAB_CONNECTION_STRING";
const string BootstrapEmailEnvVar = "BootstrapAdmin__Email";
const string BootstrapPasswordEnvVar = "BootstrapAdmin__Password";
const string BootstrapDisplayNameEnvVar = "BootstrapAdmin__DisplayName";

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

        var adminEmail = Environment.GetEnvironmentVariable(BootstrapEmailEnvVar);
        var adminPassword = Environment.GetEnvironmentVariable(BootstrapPasswordEnvVar);
        var adminDisplayName = Environment.GetEnvironmentVariable(BootstrapDisplayNameEnvVar)
            ?? IdentityRoleNames.AdministratorDisplayName;

        if (!string.IsNullOrWhiteSpace(adminEmail) && !string.IsNullOrWhiteSpace(adminPassword))
        {
            var bootstrap = new BootstrapAdminService(
                identityDb,
                new AspNetPasswordHasherService(),
                new SystemClock());

            var outcome = await bootstrap.EnsureFirstAdminAsync(
                new BootstrapAdminInput(adminEmail, adminPassword, adminDisplayName));

            switch (outcome.Value)
            {
                case BootstrapAdminStatus.Created:
                    Console.WriteLine("Bootstrapped initial Administrator account (credentials never logged).");
                    break;
                case BootstrapAdminStatus.SkippedAlreadyExists:
                    Console.WriteLine("Administrator bootstrap skipped (already exists).");
                    break;
                default:
                    Console.Error.WriteLine("Administrator bootstrap validation failed.");
                    return ExitFailure;
            }
        }
    }

    Console.WriteLine("Applying Content module migrations...");
    var contentOptions = new DbContextOptionsBuilder<ContentDbContext>()
        .UseSqlServer(connectionString, sql =>
            sql.MigrationsHistoryTable(ContentSchema.MigrationsHistoryTable, ContentSchema.Name))
        .Options;

    await using (var contentDb = new ContentDbContext(contentOptions))
    {
        await contentDb.Database.MigrateAsync();
        var seededExercises = await SpanishExerciseBankSeeder.SeedAsync(contentDb);
        if (seededExercises > 0)
        {
            Console.WriteLine($"Seeded {seededExercises} Spanish exercises into the exercise bank.");
        }

        var seededLexemes = await SpanishLexemeBankSeeder.SeedAsync(contentDb);
        if (seededLexemes > 0)
        {
            Console.WriteLine($"Seeded {seededLexemes} Spanish lexemes into the vocabulary bank.");
        }

        var seededGrammarAndRewards = await GrammarAndRewardsSeeder.SeedAsync(contentDb);
        if (seededGrammarAndRewards > 0)
        {
            Console.WriteLine($"Seeded {seededGrammarAndRewards} grammar topics, achievements, challenges, and reward rules.");
        }
    }

    Console.WriteLine("Applying AI module migrations...");
    var aiOptions = new DbContextOptionsBuilder<AiDbContext>()
        .UseSqlServer(connectionString, sql =>
            sql.MigrationsHistoryTable(AiSchema.MigrationsHistoryTable, AiSchema.Name))
        .Options;

    await using (var aiDb = new AiDbContext(aiOptions))
    {
        await aiDb.Database.MigrateAsync();
        var seededAgents = await AiAgentSeeder.SeedAsync(aiDb);
        if (seededAgents > 0)
        {
            Console.WriteLine($"Seeded {seededAgents} AI agent configuration(s).");
        }
    }

    Console.WriteLine("Applying Billing module migrations...");
    var billingOptions = new DbContextOptionsBuilder<BillingDbContext>()
        .UseSqlServer(connectionString, sql =>
            sql.MigrationsHistoryTable(BillingSchema.MigrationsHistoryTable, BillingSchema.Name))
        .Options;

    await using (var billingDb = new BillingDbContext(billingOptions))
    {
        await billingDb.Database.MigrateAsync();
    }

    Console.WriteLine("All module migrations applied successfully.");
    return ExitSuccess;
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Migration failed: {ex.Message}");
    return ExitFailure;
}
