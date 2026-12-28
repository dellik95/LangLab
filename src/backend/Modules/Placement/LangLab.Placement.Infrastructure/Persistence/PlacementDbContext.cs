using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.BuildingBlocks.Infrastructure.Persistence.Configurations;
using LangLab.Placement.Domain.Constants;
using LangLab.Placement.Domain.Entities;
using LangLab.Placement.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Placement.Infrastructure.Persistence;

public sealed class PlacementDbContext(DbContextOptions<PlacementDbContext> options) : DbContext(options)
{
    public DbSet<PlacementAttempt> PlacementAttempts => Set<PlacementAttempt>();
    public DbSet<PlacementAnswer> PlacementAnswers => Set<PlacementAnswer>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<ProcessedMessage> ProcessedMessages => Set<ProcessedMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(PlacementSchema.Name);

        modelBuilder.ApplyConfiguration(new PlacementAttemptConfiguration());
        modelBuilder.ApplyConfiguration(new PlacementAnswerConfiguration());
        modelBuilder.ApplyConfiguration(new DeletionReceiptConfiguration());
        modelBuilder.ConfigureOutboxTables(PlacementSchema.Name);
    }
}
