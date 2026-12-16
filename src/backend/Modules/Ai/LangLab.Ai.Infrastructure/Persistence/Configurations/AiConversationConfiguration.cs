using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Ai.Infrastructure.Persistence.Configurations;

internal sealed class AiConversationConfiguration : IEntityTypeConfiguration<AiConversation>
{
    private const int LastMessagePreviewMaxLength = 200;
    private const string TableName = "AiConversations";

    public void Configure(EntityTypeBuilder<AiConversation> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.TargetLanguage).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
        entity.Property(x => x.InstructionLocale).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
        entity.Property(x => x.LevelCode).HasMaxLength(AiLimits.LevelCodeMaxLength).IsRequired();
        entity.Property(x => x.Mode).HasMaxLength(AiLimits.TutorModeMaxLength).IsRequired();
        entity.Property(x => x.Title).HasMaxLength(AiLimits.TutorTitleMaxLength).IsRequired();
        entity.Property(x => x.LastMessagePreview).HasMaxLength(LastMessagePreviewMaxLength);

        entity.Property(x => x.MessageCount).IsConcurrencyToken();
        entity.HasMany(x => x.Messages)
            .WithOne()
            .HasForeignKey(m => m.ConversationId)
            .OnDelete(DeleteBehavior.Cascade);
        entity.Navigation(x => x.Messages).UsePropertyAccessMode(PropertyAccessMode.Field);

        entity.HasIndex(x => new { x.OwnerId, x.UpdatedAtUtc });
    }
}
