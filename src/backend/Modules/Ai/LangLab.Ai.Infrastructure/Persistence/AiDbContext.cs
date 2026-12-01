using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace LangLab.Ai.Infrastructure.Persistence;

public sealed class AiDbContext(DbContextOptions<AiDbContext> options) : DbContext(options)
{
    public DbSet<AgentVersion> AgentVersions => Set<AgentVersion>();
    public DbSet<AiQuota> AiQuotas => Set<AiQuota>();
    public DbSet<UsageReservation> UsageReservations => Set<UsageReservation>();
    public DbSet<AiExecutionLog> AiExecutionLogs => Set<AiExecutionLog>();
    public DbSet<TranslationEntry> TranslationEntries => Set<TranslationEntry>();
    public DbSet<AiSafetyReport> AiSafetyReports => Set<AiSafetyReport>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<ProcessedMessage> ProcessedMessages => Set<ProcessedMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(AiSchema.Name);

        modelBuilder.Entity<AgentVersion>(entity =>
        {
            entity.ToTable("AgentVersions");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.AgentKey).HasMaxLength(AiLimits.AgentKeyMaxLength).IsRequired();
            entity.Property(x => x.Provider).HasMaxLength(AiLimits.ProviderMaxLength).IsRequired();
            entity.Property(x => x.Model).HasMaxLength(AiLimits.ModelMaxLength).IsRequired();
            entity.Property(x => x.PromptVersion).HasMaxLength(AiLimits.VersionMaxLength).IsRequired();
            entity.Property(x => x.SchemaVersion).HasMaxLength(AiLimits.VersionMaxLength).IsRequired();
            entity.Property(x => x.SystemPromptTemplate).IsRequired();
            entity.Property(x => x.EnabledToolsJson).IsRequired();
            entity.Property(x => x.InputPricePer1kTokensUsd).HasPrecision(10, 6);
            entity.Property(x => x.OutputPricePer1kTokensUsd).HasPrecision(10, 6);

            entity.HasIndex(x => new { x.AgentKey, x.Version }).IsUnique();
            entity.HasIndex(x => new { x.AgentKey, x.IsActive });
        });

        modelBuilder.Entity<AiQuota>(entity =>
        {
            entity.ToTable("AiQuotas");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.AgentKey).HasMaxLength(AiLimits.AgentKeyMaxLength).IsRequired();
            entity.Property(x => x.PeriodKey).HasMaxLength(AiLimits.BucketMaxLength).IsRequired();
            entity.Property(x => x.MonthlySpendCapUsd).HasPrecision(10, 4);
            entity.Property(x => x.SpentUsd).HasPrecision(10, 6);
            entity.Property(x => x.RowVersion).IsRowVersion();

            entity.HasIndex(x => new { x.UserId, x.AgentKey, x.PeriodKey }).IsUnique();
        });

        modelBuilder.Entity<UsageReservation>(entity =>
        {
            entity.ToTable("UsageReservations");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.RequestId).HasMaxLength(AiLimits.RequestIdMaxLength).IsRequired();
            entity.Property(x => x.AgentKey).HasMaxLength(AiLimits.AgentKeyMaxLength).IsRequired();
            entity.Property(x => x.Bucket).HasMaxLength(AiLimits.BucketMaxLength).IsRequired();
            entity.Property(x => x.State).HasConversion<string>().HasMaxLength(24).IsRequired();
            entity.Property(x => x.TraceId).HasMaxLength(AiLimits.TraceIdMaxLength).IsRequired();

            entity.HasIndex(x => new { x.UserId, x.RequestId }).IsUnique();
            entity.HasIndex(x => new { x.UserId, x.AgentKey, x.Bucket });
        });

        modelBuilder.Entity<AiExecutionLog>(entity =>
        {
            entity.ToTable("AiExecutionLogs");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.RequestId).HasMaxLength(AiLimits.RequestIdMaxLength).IsRequired();
            entity.Property(x => x.AgentKey).HasMaxLength(AiLimits.AgentKeyMaxLength).IsRequired();
            entity.Property(x => x.Provider).HasMaxLength(AiLimits.ProviderMaxLength).IsRequired();
            entity.Property(x => x.Model).HasMaxLength(AiLimits.ModelMaxLength).IsRequired();
            entity.Property(x => x.PromptVersion).HasMaxLength(AiLimits.VersionMaxLength).IsRequired();
            entity.Property(x => x.TargetLanguage).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
            entity.Property(x => x.InstructionLocale).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
            entity.Property(x => x.LevelCode).HasMaxLength(AiLimits.LevelCodeMaxLength).IsRequired();
            entity.Property(x => x.CostUsd).HasPrecision(10, 6);
            entity.Property(x => x.Currency).HasMaxLength(AiLimits.CurrencyMaxLength).IsRequired();
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            entity.Property(x => x.ErrorCode).HasMaxLength(AiLimits.ErrorCodeMaxLength);
            entity.Property(x => x.TraceId).HasMaxLength(AiLimits.TraceIdMaxLength).IsRequired();

            entity.HasIndex(x => new { x.UserId, x.CreatedAtUtc });
            entity.HasIndex(x => x.TraceId);
        });

        modelBuilder.Entity<TranslationEntry>(entity =>
        {
            entity.ToTable("TranslationEntries");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.RequestId).HasMaxLength(AiLimits.RequestIdMaxLength).IsRequired();
            entity.Property(x => x.SourceLanguage).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
            entity.Property(x => x.TargetLanguage).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
            entity.Property(x => x.InstructionLocale).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
            entity.Property(x => x.LevelCode).HasMaxLength(AiLimits.LevelCodeMaxLength).IsRequired();
            entity.Property(x => x.SourceText).HasMaxLength(AiLimits.TranslationTextMaxLength).IsRequired();
            entity.Property(x => x.TranslatedText).HasMaxLength(1500).IsRequired();
            entity.Property(x => x.ExplanationJson).IsRequired();
            entity.Property(x => x.TraceId).HasMaxLength(AiLimits.TraceIdMaxLength).IsRequired();

            entity.HasIndex(x => new { x.UserId, x.CreatedAtUtc });
            entity.HasIndex(x => new { x.UserId, x.RequestId }).IsUnique();
        });

        modelBuilder.Entity<AiSafetyReport>(entity =>
        {
            entity.ToTable("AiSafetyReports");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.AgentKey).HasMaxLength(AiLimits.AgentKeyMaxLength).IsRequired();
            entity.Property(x => x.TraceId).HasMaxLength(AiLimits.TraceIdMaxLength).IsRequired();
            entity.Property(x => x.Reason).HasMaxLength(AiLimits.ReportReasonMaxLength).IsRequired();
            entity.Property(x => x.Snippet).HasMaxLength(AiLimits.ReportSnippetMaxLength);
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();

            entity.HasIndex(x => x.TraceId);
            entity.HasIndex(x => x.CreatedAtUtc);
        });

        modelBuilder.ConfigureOutboxTables(AiSchema.Name);
    }
}

public sealed class AiDbContextFactory : IDesignTimeDbContextFactory<AiDbContext>
{
    public AiDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<AiDbContext>();
        var connectionString = Environment.GetEnvironmentVariable("LANGLAB_CONNECTION_STRING")
            ?? DatabaseConfiguration.DesignTimeConnectionString;

        optionsBuilder.UseSqlServer(connectionString, sql =>
            sql.MigrationsHistoryTable(AiSchema.MigrationsHistoryTable, AiSchema.Name));

        return new AiDbContext(optionsBuilder.Options);
    }
}
