using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.BuildingBlocks.Infrastructure.Persistence.Configurations;
using LangLab.Speech.Domain.Constants;
using LangLab.Speech.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Speech.Infrastructure.Persistence;

public sealed class SpeechDbContext(DbContextOptions<SpeechDbContext> options) : DbContext(options)
{
    public DbSet<SpeechAudioAsset> SpeechAudioAssets => Set<SpeechAudioAsset>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<ProcessedMessage> ProcessedMessages => Set<ProcessedMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema(SpeechSchema.Name);

        modelBuilder.ApplyConfiguration(new DeletionReceiptConfiguration());
        modelBuilder.ConfigureOutboxTables(SpeechSchema.Name);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SpeechDbContext).Assembly);
    }
}
