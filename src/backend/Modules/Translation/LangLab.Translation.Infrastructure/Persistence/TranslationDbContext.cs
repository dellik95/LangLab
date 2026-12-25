using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.BuildingBlocks.Infrastructure.Persistence.Configurations;
using LangLab.Translation.Domain.Constants;
using LangLab.Translation.Domain.Entities;
using LangLab.Translation.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Translation.Infrastructure.Persistence;

public sealed class TranslationDbContext(DbContextOptions<TranslationDbContext> options) : DbContext(options)
{
    public DbSet<TranslationEntry> TranslationEntries => Set<TranslationEntry>();
    public DbSet<TranslationAdmissionState> TranslationAdmissionStates => Set<TranslationAdmissionState>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<ProcessedMessage> ProcessedMessages => Set<ProcessedMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(TranslationSchema.Name);

        modelBuilder.ApplyConfiguration(new TranslationAttemptConfiguration());
        modelBuilder.ApplyConfiguration(new TranslationGenerationConfiguration());
        modelBuilder.ApplyConfiguration(new TranslationProviderSettingsConfiguration());
        modelBuilder.ApplyConfiguration(new TranslationAdmissionStateConfiguration());
        modelBuilder.ApplyConfiguration(new TranslationEntryConfiguration());
        modelBuilder.ApplyConfiguration(new DeletionReceiptConfiguration());
        modelBuilder.ConfigureOutboxTables(TranslationSchema.Name);
        modelBuilder.ApplyConfiguration(new TranslationAuditSchedule());
    }
}
