using LangLab.BuildingBlocks.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Translation.Infrastructure.Persistence.Configurations;

// Additional fields belong to the Ai outbox only. Other module schemas stay unchanged.
internal sealed class TranslationAuditSchedule : IEntityTypeConfiguration<OutboxMessage>
{
    internal const string NextAttempt = "TranslationRetryAtUtc";

    public void Configure(EntityTypeBuilder<OutboxMessage> entity)
    {
        entity.Property<DateTimeOffset?>(NextAttempt);
        entity.Property(m => m.RetryCount).IsConcurrencyToken();
        entity.Property(m => m.ProcessedAtUtc).IsConcurrencyToken();
        entity.HasIndex(nameof(OutboxMessage.Type), NextAttempt)
            .HasFilter("[ProcessedAtUtc] IS NULL");
    }
}
