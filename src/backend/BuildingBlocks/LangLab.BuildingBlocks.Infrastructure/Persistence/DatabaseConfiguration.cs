using LangLab.BuildingBlocks.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;

namespace LangLab.BuildingBlocks.Infrastructure.Persistence;

public static class DatabaseConfiguration
{
    public const string DefaultConnectionName = "DefaultConnection";
    public const string OutboxMessagesTable = "OutboxMessages";
    public const string ProcessedMessagesTable = "ProcessedMessages";
    // EF sentinel must sit outside persisted enum values, including the zero-valued state.
    public const int UnsetEnumValue = -1;
    public const int Sha256HexLength = 64;
    public const int OutboxTypeMaxLength = 256;
    public const int OutboxDedupeKeyMaxLength = 128;
    public const int OutboxErrorMaxLength = 2000;
    public const int HandlerNameMaxLength = 256;
    public const string DesignTimeConnectionString =
        "Server=(localdb)\\mssqllocaldb;Database=LangLabDesignTime;Trusted_Connection=True;TrustServerCertificate=True;";

    public static void ConfigureOutboxTables(this ModelBuilder modelBuilder, string schema)
    {
        modelBuilder.ApplyConfiguration(new OutboxMessageConfiguration(schema));

        modelBuilder.ApplyConfiguration(new ProcessedMessageConfiguration(schema));
    }
}
