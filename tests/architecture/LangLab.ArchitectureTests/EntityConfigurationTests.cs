using LangLab.Ai.Infrastructure.Persistence;
using LangLab.Billing.Infrastructure.Persistence;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Content.Infrastructure.Persistence;
using LangLab.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LangLab.ArchitectureTests;

public sealed class EntityConfigurationTests
{
    [Fact]
    public void Each_module_applies_its_entity_configurations_and_matches_the_SQL_Server_snapshot()
    {
        Verify(new AiDbContext(Options<AiDbContext>()));
        Verify(new BillingDbContext(Options<BillingDbContext>()));
        Verify(new ContentDbContext(Options<ContentDbContext>()));
        Verify(new IdentityDbContext(Options<IdentityDbContext>()));
    }

    private static DbContextOptions<T> Options<T>() where T : DbContext =>
        new DbContextOptionsBuilder<T>().UseSqlServer(DatabaseConfiguration.DesignTimeConnectionString).Options;

    private static void Verify(DbContext context)
    {
        using (context)
        {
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
            Assert.False(context.Database.HasPendingModelChanges(), context.GetType().Name);
        }
    }
}
