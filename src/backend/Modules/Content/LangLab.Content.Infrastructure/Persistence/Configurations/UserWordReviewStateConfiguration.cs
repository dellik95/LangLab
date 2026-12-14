using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class UserWordReviewStateConfiguration : IEntityTypeConfiguration<UserWordReviewState>
{
    private const int StateMaxLength = 24;
    private const string TableName = "UserWordReviewStates";

    public void Configure(EntityTypeBuilder<UserWordReviewState> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.UserWordId);
        entity.Property(x => x.Version).IsConcurrencyToken();
        entity.Property(x => x.AlgorithmVersion).HasMaxLength(VocabularyLimits.AlgorithmVersionMaxLength).IsRequired();
        entity.Property(x => x.State).HasConversion<string>().HasMaxLength(StateMaxLength).IsRequired();
        entity.HasIndex(x => x.DueAtUtc);
    }
}
