using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Infrastructure.Persistence;
using LangLab.Billing.Domain.Constants;
using LangLab.Billing.Infrastructure.Persistence;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Community.Domain.Constants;
using LangLab.Community.Infrastructure.Persistence;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Infrastructure.Persistence;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Infrastructure.Persistence;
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
using Xunit;

namespace LangLab.ArchitectureTests;

public sealed class EntityConfigurationTests
{
    [Fact]
    public void Each_module_applies_its_entity_configurations_and_matches_the_SQL_Server_snapshot()
    {
        Verify(new AiDbContext(Options<AiDbContext>()), AiSchema.Name);
        Verify(new BillingDbContext(Options<BillingDbContext>()), BillingSchema.Name);
        Verify(new CommunityDbContext(Options<CommunityDbContext>()), CommunitySchema.Name);
        Verify(new ContentDbContext(Options<ContentDbContext>()), ContentSchema.Name);
        Verify(new IdentityDbContext(Options<IdentityDbContext>()), IdentitySchema.Name);
        Verify(new KnowledgeDbContext(Options<KnowledgeDbContext>()), KnowledgeSchema.Name);
        Verify(new NotificationsDbContext(Options<NotificationsDbContext>()), NotificationsSchema.Name);
        Verify(new PlacementDbContext(Options<PlacementDbContext>()), PlacementSchema.Name);
        Verify(new SpeechDbContext(Options<SpeechDbContext>()), SpeechSchema.Name);
        Verify(new TranslationDbContext(Options<TranslationDbContext>()), TranslationSchema.Name);
    }

    private static DbContextOptions<T> Options<T>() where T : DbContext =>
        new DbContextOptionsBuilder<T>().UseSqlServer(DatabaseConfiguration.DesignTimeConnectionString).Options;

    private static void Verify(DbContext context, string expectedSchema)
    {
        using (context)
        {
            var relational = context.Model.GetRelationalModel();
            Assert.Equal(expectedSchema, context.Model.GetDefaultSchema());
            Assert.NotEmpty(relational.Tables);
            Assert.All(relational.Tables, table =>
            {
                Assert.Equal(expectedSchema, table.Schema);
                Assert.All(table.ForeignKeyConstraints, key => Assert.Equal(expectedSchema, key.PrincipalTable.Schema));
            });
            Assert.All(relational.Views, view => Assert.Equal(expectedSchema, view.Schema));
            Assert.All(context.Model.GetSequences(), sequence => Assert.Equal(expectedSchema, sequence.Schema));
            SchemaOwnership.VerifyMigrationHistory(context, expectedSchema);

            var module = context.GetType().Assembly;
            var shared = typeof(DeletionReceipt).Assembly;
            var configurations = new[] { module, shared }
                .SelectMany(a => a.GetTypes())
                .Where(t => !t.IsAbstract)
                .SelectMany(t => t.GetInterfaces())
                .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEntityTypeConfiguration<>))
                .Select(i => i.GenericTypeArguments.Single())
                .ToHashSet();
            var entities = context.Model.GetEntityTypes().Where(t => !t.IsOwned()).Select(t => t.ClrType).ToHashSet();
            Assert.NotEmpty(entities);
            Assert.Empty(entities.Except(configurations));
            Assert.Empty(configurations.Except(entities));
            Assert.Contains(typeof(LangLab.BuildingBlocks.Infrastructure.Outbox.OutboxMessage), entities);
            Assert.Contains(typeof(LangLab.BuildingBlocks.Infrastructure.Outbox.ProcessedMessage), entities);
            Assert.False(context.Database.HasPendingModelChanges(), context.GetType().Name);
        }
    }
}
