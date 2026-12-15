using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Ai.Infrastructure.Persistence.Configurations;

internal sealed class AiMessageConfiguration : IEntityTypeConfiguration<AiMessage>
{
    private const int RoleMaxLength = 24;
    private const int StateMaxLength = 24;
    private const string TableName = "AiMessages";
    private const string IndexFilter = "[ClientMessageId] IS NOT NULL";

    public void Configure(EntityTypeBuilder<AiMessage> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Role).HasConversion<string>().HasMaxLength(RoleMaxLength).IsRequired();
        entity.Property(x => x.State).HasConversion<string>().HasMaxLength(StateMaxLength).IsRequired().IsConcurrencyToken();
        entity.Property(x => x.Attempt).HasDefaultValue(0).IsConcurrencyToken();
        entity.HasIndex(x => x.ReplyToMessageId).IsUnique().HasFilter("[ReplyToMessageId] IS NOT NULL");
        entity.Property(x => x.Content).IsRequired();
        entity.Property(x => x.ClientMessageId).HasMaxLength(AiLimits.RequestIdMaxLength);
        entity.Property(x => x.PromptVersion).HasMaxLength(AiLimits.VersionMaxLength);
        entity.Property(x => x.Model).HasMaxLength(AiLimits.ModelMaxLength);
        entity.Property(x => x.TraceId).HasMaxLength(AiLimits.TraceIdMaxLength);
        entity.Property(x => x.ErrorCode).HasMaxLength(AiLimits.ErrorCodeMaxLength);

        entity.HasIndex(x => new { x.ConversationId, x.Sequence }).IsUnique();
        entity.HasIndex(x => new { x.ConversationId, x.ClientMessageId })
            .IsUnique()
            .HasFilter(IndexFilter);
    }
}
