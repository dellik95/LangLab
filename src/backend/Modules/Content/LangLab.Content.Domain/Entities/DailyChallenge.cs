using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Domain.Entities;

public sealed class DailyChallenge : Entity<Guid>
{
    private DailyChallenge() { }

    public string Code { get; private set; } = string.Empty;
    public string TitleUk { get; private set; } = string.Empty;
    public string TitleEn { get; private set; } = string.Empty;
    public string DescriptionUk { get; private set; } = string.Empty;
    public string DescriptionEn { get; private set; } = string.Empty;
    public string MetricKey { get; private set; } = "daily_xp";
    public int TargetValue { get; private set; } = 30;
    public int XpReward { get; private set; } = 15;
    public int Position { get; private set; } = 1;
    public bool IsActive { get; private set; } = true;

    public static DailyChallenge Create(
        string code,
        string titleUk,
        string titleEn,
        string descriptionUk,
        string descriptionEn,
        string metricKey,
        int targetValue,
        int xpReward,
        int position) => new()
    {
        Id = Guid.CreateVersion7(),
        Code = code.Trim().ToLowerInvariant(),
        TitleUk = titleUk.Trim(),
        TitleEn = titleEn.Trim(),
        DescriptionUk = descriptionUk.Trim(),
        DescriptionEn = descriptionEn.Trim(),
        MetricKey = metricKey.Trim().ToLowerInvariant(),
        TargetValue = Math.Max(1, targetValue),
        XpReward = Math.Max(0, xpReward),
        Position = Math.Max(1, position),
        IsActive = true
    };
}
