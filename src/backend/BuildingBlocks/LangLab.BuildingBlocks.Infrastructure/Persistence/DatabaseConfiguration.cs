using LangLab.BuildingBlocks.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;

namespace LangLab.BuildingBlocks.Infrastructure.Persistence;

public static class DatabaseConfiguration
{
    public const string DefaultConnectionName = "DefaultConnection";
    public const string OutboxMessagesTable = "OutboxMessages";
    public const string ProcessedMessagesTable = "ProcessedMessages";
    public const int OutboxTypeMaxLength = 256;
    public const int OutboxDedupeKeyMaxLength = 128;
    public const int OutboxErrorMaxLength = 2000;
    public const int HandlerNameMaxLength = 256;
    public const string DesignTimeConnectionString =
        "Server=(localdb)\\mssqllocaldb;Database=LangLabDesignTime;Trusted_Connection=True;TrustServerCertificate=True;";

    public static void ConfigureOutboxTables(this ModelBuilder modelBuilder, string schema)
    {
        modelBuilder.Entity<OutboxMessage>(entity =>
        {
            entity.ToTable(OutboxMessagesTable, schema);
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Type).HasMaxLength(OutboxTypeMaxLength).IsRequired();
            entity.Property(x => x.PayloadJson).IsRequired();
            entity.Property(x => x.Error).HasMaxLength(OutboxErrorMaxLength);
            entity.Property(x => x.DedupeKey).HasMaxLength(OutboxDedupeKeyMaxLength);
            entity.HasIndex(x => x.ProcessedAtUtc);
            entity.HasIndex(x => x.DedupeKey).IsUnique().HasFilter("[DedupeKey] IS NOT NULL");
        });

        modelBuilder.Entity<ProcessedMessage>(entity =>
        {
            entity.ToTable(ProcessedMessagesTable, schema);
            entity.HasKey(x => new { x.MessageId, x.HandlerName });
            entity.Property(x => x.HandlerName).HasMaxLength(HandlerNameMaxLength).IsRequired();
        });
    }
}
