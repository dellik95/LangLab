using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Ai.Infrastructure.Persistence.Configurations;

internal sealed class RoleplaySessionConfiguration : IEntityTypeConfiguration<RoleplaySession>
{
    private const int StatusMaxLength = 24;
    private const string TableName = "RoleplaySessions";

    public void Configure(EntityTypeBuilder<RoleplaySession> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.ScenarioId).HasMaxLength(AiLimits.ScenarioIdMaxLength).IsRequired();
        entity.Property(x => x.TargetLanguage).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
        entity.Property(x => x.InstructionLocale).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
        entity.Property(x => x.LevelCode).HasMaxLength(AiLimits.LevelCodeMaxLength).IsRequired();
        entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(StatusMaxLength).IsRequired();
        entity.Property(x => x.CompletedMissionsJson).IsRequired();

        entity.HasIndex(x => new { x.OwnerUserId, x.UpdatedAtUtc });
        entity.HasIndex(x => x.ConversationId).IsUnique();
    }
}
