using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Infrastructure.Persistence;
using LangLab.Billing.Domain.Constants;
using LangLab.Billing.Infrastructure.Persistence;
using LangLab.BuildingBlocks.Infrastructure.Runtime;
using LangLab.Community.Domain.Constants;
using LangLab.Community.Infrastructure.Persistence;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Infrastructure.Persistence;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Infrastructure.Bootstrap;
using LangLab.Identity.Infrastructure.Persistence;
using LangLab.Identity.Infrastructure.Security;
using LangLab.Knowledge.Domain.Constants;
using LangLab.Knowledge.Infrastructure.Persistence;
using LangLab.Notifications.Domain.Constants;
using LangLab.Notifications.Infrastructure.Persistence;
using LangLab.Placement.Domain.Constants;
using LangLab.Placement.Infrastructure.Persistence;
using LangLab.Speech.Domain.Constants;
using LangLab.Speech.Infrastructure.Persistence;
using LangLab.Translation.Domain.Constants;
using LangLab.Translation.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

const int ExitSuccess = 0;
const int ExitFailure = 1;
const string ConnectionEnvVar = "ConnectionStrings__DefaultConnection";
const string BootstrapEmailEnvVar = "BootstrapAdmin__Email";
const string BootstrapPasswordEnvVar = "BootstrapAdmin__Password";
const string BootstrapDisplayNameEnvVar = "BootstrapAdmin__DisplayName";

var connectionString = args.FirstOrDefault(a => !a.StartsWith("--", StringComparison.Ordinal))
    ?? Environment.GetEnvironmentVariable(ConnectionEnvVar);

if (string.IsNullOrWhiteSpace(connectionString))
{
    Console.Error.WriteLine($"Missing SQL Server connection string. Set {ConnectionEnvVar} or pass it as the first argument.");
    return ExitFailure;
}

try
{
    await RunStageAsync("Identity", ApplyIdentityAsync);
    await RunStageAsync("Notifications", ApplyNotificationsAsync);
    await RunStageAsync("Content", ApplyContentAsync);
    await RunStageAsync("Placement", ApplyPlacementAsync);
    await RunStageAsync("Speech", ApplySpeechAsync);
    await RunStageAsync("Community", ApplyCommunityAsync);
    await RunStageAsync("AI", ApplyAiAsync);
    await RunStageAsync("Knowledge", ApplyKnowledgeAsync);
    await RunStageAsync("Translation", ApplyTranslationAsync);
    await RunStageAsync("Billing", ApplyBillingAsync);

    Console.WriteLine("All module migrations applied successfully.");
    return ExitSuccess;
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Migration failed ({ex.GetType().Name}).");
    return ExitFailure;
}


static async Task RunStageAsync(string name, Func<Task> apply)
{
    var timer = System.Diagnostics.Stopwatch.StartNew();
    Console.WriteLine($"Starting {name} migrations and initialization.");
    try
    {
        await apply();
        Console.WriteLine($"Completed {name} in {timer.ElapsedMilliseconds} ms.");
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"{name} failed after {timer.ElapsedMilliseconds} ms ({ex.GetType().Name}).");
        throw;
    }
}

// Keep the upgrade receipt in the owning SQL Server schema. Data and receipt commit together.
static async Task ApplyDataUpgradeOnceAsync(DbContext db, string schema, Func<Task> apply)
{
    const string upgrade = "LangLab.DataUpgrade.20261220";
    await using var tx = await db.Database.BeginTransactionAsync();
    var applied = await db.Database.SqlQuery<int>($"""
        SELECT COUNT(*) AS [Value] FROM sys.extended_properties
        WHERE class_desc = 'SCHEMA' AND major_id = SCHEMA_ID({schema}) AND name = {upgrade}
        """).SingleAsync();
    if (applied == 0)
    {
        await apply();
        await db.Database.ExecuteSqlAsync($"""
            EXEC sys.sp_addextendedproperty @name = {upgrade}, @value = 1,
                @level0type = N'SCHEMA', @level0name = {schema}
            """);
    }
    await tx.CommitAsync();
}

async Task ApplyIdentityAsync()
{
    var identityOptions = new DbContextOptionsBuilder<IdentityDbContext>()
        .UseSqlServer(connectionString, sql =>
            sql.MigrationsHistoryTable(IdentitySchema.MigrationsHistoryTable, IdentitySchema.Name))
        .Options;

    await using (var identityDb = new IdentityDbContext(identityOptions))
    {
        await identityDb.Database.MigrateAsync();
        await ApplyDataUpgradeOnceAsync(identityDb, IdentitySchema.Name, () => IdentityDataUpgrade.ApplyAsync(identityDb));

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
                    throw new InvalidOperationException("Administrator bootstrap validation failed.");
            }
        }
    }
}

async Task ApplyNotificationsAsync()
{
    var notificationsOptions = new DbContextOptionsBuilder<NotificationsDbContext>()
        .UseSqlServer(connectionString, sql =>
            sql.MigrationsHistoryTable(NotificationsSchema.MigrationsHistoryTable, NotificationsSchema.Name))
        .Options;

    await using var notificationsDb = new NotificationsDbContext(notificationsOptions);
    await notificationsDb.Database.MigrateAsync();
}

async Task ApplyContentAsync()
{
    var contentOptions = new DbContextOptionsBuilder<ContentDbContext>()
        .UseSqlServer(connectionString, sql =>
            sql.MigrationsHistoryTable(ContentSchema.MigrationsHistoryTable, ContentSchema.Name))
        .Options;

    await using (var contentDb = new ContentDbContext(contentOptions))
    {
        await contentDb.Database.MigrateAsync();
        await ApplyDataUpgradeOnceAsync(contentDb, ContentSchema.Name, () => ContentDataUpgrade.ApplyAsync(contentDb));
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
}

async Task ApplyPlacementAsync()
{
    var placementOptions = new DbContextOptionsBuilder<PlacementDbContext>()
        .UseSqlServer(connectionString, sql =>
            sql.MigrationsHistoryTable(PlacementSchema.MigrationsHistoryTable, PlacementSchema.Name))
        .Options;

    await using var placementDb = new PlacementDbContext(placementOptions);
    await placementDb.Database.MigrateAsync();
    await ApplyDataUpgradeOnceAsync(placementDb, PlacementSchema.Name, () => PlacementDataUpgrade.ApplyAsync(placementDb));
}

async Task ApplySpeechAsync()
{
    var speechOptions = new DbContextOptionsBuilder<SpeechDbContext>()
        .UseSqlServer(connectionString, sql =>
            sql.MigrationsHistoryTable(SpeechSchema.MigrationsHistoryTable, SpeechSchema.Name))
        .Options;

    await using var speechDb = new SpeechDbContext(speechOptions);
    await speechDb.Database.MigrateAsync();
}

async Task ApplyCommunityAsync()
{
    var communityOptions = new DbContextOptionsBuilder<CommunityDbContext>()
        .UseSqlServer(connectionString, sql =>
            sql.MigrationsHistoryTable(CommunitySchema.MigrationsHistoryTable, CommunitySchema.Name))
        .Options;

    await using var communityDb = new CommunityDbContext(communityOptions);
    await communityDb.Database.MigrateAsync();
}

async Task ApplyAiAsync()
{
    var aiOptions = new DbContextOptionsBuilder<AiDbContext>()
        .UseSqlServer(connectionString, sql =>
            sql.MigrationsHistoryTable(AiSchema.MigrationsHistoryTable, AiSchema.Name))
        .Options;

    await using (var aiDb = new AiDbContext(aiOptions))
    {
        await aiDb.Database.MigrateAsync();
        await ApplyDataUpgradeOnceAsync(aiDb, AiSchema.Name, () => AiDataUpgrade.ApplyAsync(aiDb));
        var seededAgents = await AiAgentSeeder.SeedAsync(aiDb);
        if (seededAgents > 0)
        {
            Console.WriteLine($"Seeded {seededAgents} AI agent configuration(s).");
        }
    }
}

async Task ApplyKnowledgeAsync()
{
    var knowledgeOptions = new DbContextOptionsBuilder<KnowledgeDbContext>()
        .UseSqlServer(connectionString, sql =>
            sql.MigrationsHistoryTable(KnowledgeSchema.MigrationsHistoryTable, KnowledgeSchema.Name))
        .Options;

    await using var knowledgeDb = new KnowledgeDbContext(knowledgeOptions);
    await knowledgeDb.Database.MigrateAsync();
}

async Task ApplyTranslationAsync()
{
    var translationOptions = new DbContextOptionsBuilder<TranslationDbContext>()
        .UseSqlServer(connectionString, sql =>
            sql.MigrationsHistoryTable(TranslationSchema.MigrationsHistoryTable, TranslationSchema.Name))
        .Options;

    await using var translationDb = new TranslationDbContext(translationOptions);
    await translationDb.Database.MigrateAsync();
}

async Task ApplyBillingAsync()
{
    var billingOptions = new DbContextOptionsBuilder<BillingDbContext>()
        .UseSqlServer(connectionString, sql =>
            sql.MigrationsHistoryTable(BillingSchema.MigrationsHistoryTable, BillingSchema.Name))
        .Options;

    await using (var billingDb = new BillingDbContext(billingOptions))
    {
        await billingDb.Database.MigrateAsync();
        await ApplyDataUpgradeOnceAsync(billingDb, BillingSchema.Name, () => BillingDataUpgrade.ApplyAsync(billingDb));
    }
}
