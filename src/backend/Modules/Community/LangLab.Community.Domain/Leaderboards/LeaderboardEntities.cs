using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Community.Domain.Leaderboards;

public sealed class LeaderboardOptIn : Entity<Guid>
{
    private LeaderboardOptIn() { }

    public Guid UserId { get; private set; }
    public string TargetLanguage { get; private set; } = "es";
    public bool IsOptedIn { get; private set; }
    public string PublicAlias { get; private set; } = string.Empty;
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public static LeaderboardOptIn Create(
        Guid userId,
        string targetLanguage,
        bool isOptedIn,
        string publicAlias,
        DateTimeOffset nowUtc)
    {
        return new LeaderboardOptIn
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            TargetLanguage = string.IsNullOrWhiteSpace(targetLanguage) ? "es" : targetLanguage.Trim().ToLowerInvariant(),
            IsOptedIn = isOptedIn,
            PublicAlias = publicAlias.Trim(),
            UpdatedAtUtc = nowUtc
        };
    }

    public void Update(bool isOptedIn, string publicAlias, DateTimeOffset nowUtc)
    {
        IsOptedIn = isOptedIn;
        PublicAlias = publicAlias.Trim();
        UpdatedAtUtc = nowUtc;
    }
}

public sealed class GroupChallenge : Entity<Guid>
{
    private GroupChallenge() { }

    public Guid TeamId { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string Metric { get; private set; } = "xp"; // xp | lessons
    public DateTimeOffset FromUtc { get; private set; }
    public DateTimeOffset ToUtc { get; private set; }
    public int TargetValue { get; private set; }
    public Guid CreatedBy { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }

    public static GroupChallenge Create(
        Guid teamId,
        string title,
        string metric,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        int targetValue,
        Guid createdBy,
        DateTimeOffset nowUtc)
    {
        var normalizedMetric = string.Equals(metric, "lessons", StringComparison.OrdinalIgnoreCase) ? "lessons" : "xp";
        return new GroupChallenge
        {
            Id = Guid.CreateVersion7(),
            TeamId = teamId,
            Title = title.Trim(),
            Metric = normalizedMetric,
            FromUtc = fromUtc,
            ToUtc = toUtc,
            TargetValue = Math.Clamp(targetValue, 1, 100000),
            CreatedBy = createdBy,
            CreatedAtUtc = nowUtc
        };
    }
}
