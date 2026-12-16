using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Testcontainers.MsSql;
using Xunit;

namespace LangLab.Api.Tests;

[Trait(TestCategories.Category, TestCategories.Integration)]
public sealed class OutboxInterceptorTests
{
    private sealed record Changed(Guid EventId, DateTimeOffset OccurredAtUtc) : IIntegrationEvent, IDomainEvent;

    private sealed class Source : Entity<Guid>
    {
        public string Name { get; set; } = string.Empty;

        public static Source Create(string name) => new() { Id = Guid.NewGuid(), Name = name };
        public void Raise(Changed change)
        {
            RaiseDomainEvent(change);
            RaiseIntegrationEvent(change);
        }
    }

    private sealed class Store(DbContextOptions<Store> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder builder)
        {
            var sources = builder.Entity<Source>();
            sources.Ignore(x => x.DomainEvents);
            sources.Ignore(x => x.IntegrationEvents);
            sources.HasIndex(x => x.Name).IsUnique();
            builder.Entity<OutboxMessage>();
        }
    }

    [Fact]
    public async Task Rollback_preserves_events_and_retry_publishes_once_in_same_or_fresh_context()
    {
        await using var sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();
        await sql.StartAsync();
        var connection = new SqlConnectionStringBuilder(sql.GetConnectionString()) { InitialCatalog = "OutboxRetry" };
        var options = new DbContextOptionsBuilder<Store>().UseSqlServer(connection.ConnectionString)
            .AddInterceptors(new DomainEventsAndOutboxInterceptor()).Options;
        await using var db = new Store(options);
        await db.Database.EnsureCreatedAsync();
        const string taken = "taken";
        db.Add(Source.Create(taken));
        await db.SaveChangesAsync();

        foreach (var fresh in new[] { false, true })
        {
            var source = Source.Create(taken);
            var change = new Changed(Guid.NewGuid(), DateTimeOffset.UtcNow);
            source.Raise(change);
            db.Add(source);
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            Assert.Single(source.IntegrationEvents);
            Assert.Single(source.DomainEvents);
            Assert.DoesNotContain(db.Set<OutboxMessage>().Local, x => x.Id == change.EventId);
            Assert.False(await db.Set<OutboxMessage>().AnyAsync(x => x.Id == change.EventId));

            source.Name = change.EventId.ToString();
            if (fresh)
            {
                db.ChangeTracker.Clear();
                using var another = new Store(options);
                another.Add(source);
                another.SaveChanges();
            }
            else await db.SaveChangesAsync();
            Assert.Empty(source.IntegrationEvents);
            Assert.Empty(source.DomainEvents);
            await db.SaveChangesAsync();
            Assert.Equal(1, await db.Set<OutboxMessage>().CountAsync(x => x.Id == change.EventId));
        }
    }
}
