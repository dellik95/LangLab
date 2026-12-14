using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Ai.Infrastructure.Persistence.Configurations;

internal sealed class AiExecutionLogConfiguration : IEntityTypeConfiguration<AiExecutionLog>
{
    private const int StatusMaxLength = 24;
    private const int CostUsdPrecision = 10;
    private const int CostUsdScale = 6;
    private const string TableName = "AiExecutionLogs";

    public void Configure(EntityTypeBuilder<AiExecutionLog> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.RequestId).HasMaxLength(AiLimits.RequestIdMaxLength).IsRequired();
        entity.Property(x => x.AgentKey).HasMaxLength(AiLimits.AgentKeyMaxLength).IsRequired();
        entity.Property(x => x.Provider).HasMaxLength(AiLimits.ProviderMaxLength).IsRequired();
        entity.Property(x => x.Model).HasMaxLength(AiLimits.ModelMaxLength).IsRequired();
        entity.Property(x => x.PromptVersion).HasMaxLength(AiLimits.VersionMaxLength).IsRequired();
        entity.Property(x => x.TargetLanguage).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
        entity.Property(x => x.InstructionLocale).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
        entity.Property(x => x.LevelCode).HasMaxLength(AiLimits.LevelCodeMaxLength).IsRequired();
        entity.Property(x => x.CostUsd).HasPrecision(CostUsdPrecision, CostUsdScale);
        entity.Property(x => x.Currency).HasMaxLength(AiLimits.CurrencyMaxLength).IsRequired();
        entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(StatusMaxLength).IsRequired();
        entity.Property(x => x.ErrorCode).HasMaxLength(AiLimits.ErrorCodeMaxLength);
        entity.Property(x => x.TraceId).HasMaxLength(AiLimits.TraceIdMaxLength).IsRequired();

        entity.HasIndex(x => new { x.UserId, x.CreatedAtUtc });
        entity.HasIndex(x => new { x.CreatedAtUtc, x.AgentKey, x.TargetLanguage })
            .IncludeProperties(x => new { x.InputTokens, x.OutputTokens, x.DurationMs, x.CostUsd });
        entity.HasIndex(x => x.TraceId);
    }
}
