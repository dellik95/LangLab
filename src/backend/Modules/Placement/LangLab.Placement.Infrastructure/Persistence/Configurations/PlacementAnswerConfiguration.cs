using LangLab.Placement.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Placement.Infrastructure.Persistence.Configurations;

internal sealed class PlacementAnswerConfiguration : IEntityTypeConfiguration<PlacementAnswer>
{
    private const int ResponseTextMaxLength = 1200;
    private const int QuestionIdMaxLength = 64;
    private const int LevelBandMaxLength = 8;
    private const int SkillMaxLength = 32;
    private const string TableName = "PlacementAnswers";

    public void Configure(EntityTypeBuilder<PlacementAnswer> entity)
    {
        entity.ToTable(TableName);
        entity.Property(x => x.Id).ValueGeneratedNever();
        entity.Property(x => x.ResponseText).HasMaxLength(ResponseTextMaxLength);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.QuestionId).HasMaxLength(QuestionIdMaxLength).IsRequired();
        entity.Property(x => x.LevelBand).HasMaxLength(LevelBandMaxLength).IsRequired();
        entity.Property(x => x.Skill).HasMaxLength(SkillMaxLength).IsRequired();
        entity.HasIndex(x => new { x.AttemptId, x.QuestionId }).IsUnique();
    }
}
