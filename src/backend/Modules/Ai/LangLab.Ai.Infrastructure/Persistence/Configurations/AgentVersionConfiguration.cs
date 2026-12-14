using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Ai.Infrastructure.Persistence.Configurations;

internal sealed class AgentVersionConfiguration : IEntityTypeConfiguration<AgentVersion>
{
    private const int StatusMaxLength = 24;
    private const int NotesMaxLength = 1000;
    private const int EvalStatusMaxLength = 24;
    private const int CostUsdPrecision = 10;
    private const int CostUsdScale = 6;
    private const string TableName = "AgentVersions";
    private const string DefaultLanguageOverridesJson = "{}";

    public void Configure(EntityTypeBuilder<AgentVersion> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.AgentKey).HasMaxLength(AiLimits.AgentKeyMaxLength).IsRequired();
        entity.Property(x => x.Provider).HasMaxLength(AiLimits.ProviderMaxLength).IsRequired();
        entity.Property(x => x.Model).HasMaxLength(AiLimits.ModelMaxLength).IsRequired();
        entity.Property(x => x.PromptVersion).HasMaxLength(AiLimits.VersionMaxLength).IsRequired();
        entity.Property(x => x.SchemaVersion).HasMaxLength(AiLimits.VersionMaxLength).IsRequired();
        entity.Property(x => x.SystemPromptTemplate).IsRequired();
        entity.Property(x => x.EnabledToolsJson).IsRequired();
        entity.Property(x => x.LanguageOverridesJson).IsRequired().HasDefaultValue(DefaultLanguageOverridesJson);
        entity.Property(x => x.IsEnabled).HasDefaultValue(true);
        entity.Property(x => x.Status)
            .HasConversion<string>()
            .HasMaxLength(StatusMaxLength)
            .HasDefaultValue(LangLab.Ai.Domain.Enums.AgentVersionStatus.Published)
            .HasSentinel((LangLab.Ai.Domain.Enums.AgentVersionStatus)DatabaseConfiguration.UnsetEnumValue)
            .IsRequired();
        entity.Property(x => x.Notes).HasMaxLength(NotesMaxLength);
        entity.Property(x => x.EvalStatus)
            .HasConversion<string>()
            .HasMaxLength(EvalStatusMaxLength)
            .HasDefaultValue(LangLab.Ai.Domain.Enums.AgentEvalStatus.Passed)
            .HasSentinel((LangLab.Ai.Domain.Enums.AgentEvalStatus)DatabaseConfiguration.UnsetEnumValue)
            .IsRequired();
        entity.Property(x => x.InputPricePer1kTokensUsd).HasPrecision(CostUsdPrecision, CostUsdScale);
        entity.Property(x => x.OutputPricePer1kTokensUsd).HasPrecision(CostUsdPrecision, CostUsdScale);

        entity.HasIndex(x => new { x.AgentKey, x.Version }).IsUnique();
        entity.HasIndex(x => new { x.AgentKey, x.IsActive });
        entity.HasIndex(x => new { x.AgentKey, x.Status });
    }
}
