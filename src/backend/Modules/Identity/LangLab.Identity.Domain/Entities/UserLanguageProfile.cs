using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Domain.Entities;

public sealed class UserLanguageProfile : AuditableEntity<Guid>, ILanguageScoped
{
    private UserLanguageProfile() { }

    public Guid UserId { get; private set; }
    public LanguageCode TargetLanguage { get; private set; }
    public string LevelScale { get; private set; } = DefaultLocales.CefrScale;
    public string? LevelCode { get; private set; }
    public int DailyGoalPoints { get; private set; } = IdentityLimits.DefaultDailyGoalPoints;
    public OnboardingStep OnboardingStep { get; private set; } = OnboardingStep.NotStarted;
    public DateTimeOffset? CompletedAtUtc { get; private set; }
    public string GoalsJson { get; private set; } = "[]";
    public string InterestsJson { get; private set; } = "[]";
    public int Version { get; private set; } = 1;

    public static UserLanguageProfile Create(Guid userId, LanguageCode targetLanguage, string levelScale) => new()
    {
        Id = Guid.CreateVersion7(),
        UserId = userId,
        TargetLanguage = targetLanguage,
        LevelScale = levelScale,
        DailyGoalPoints = IdentityLimits.DefaultDailyGoalPoints,
        OnboardingStep = OnboardingStep.NotStarted,
        Version = 1
    };

    public void ApplyUpdate(
        string? levelScale,
        string? levelCode,
        int? dailyGoalPoints,
        OnboardingStep? step,
        string? goalsJson,
        string? interestsJson,
        bool markCompleted,
        DateTimeOffset nowUtc)
    {
        if (levelScale is not null)
        {
            LevelScale = levelScale;
        }

        if (levelCode is not null)
        {
            LevelCode = levelCode;
        }

        if (dailyGoalPoints.HasValue)
        {
            DailyGoalPoints = dailyGoalPoints.Value;
        }

        if (step.HasValue)
        {
            OnboardingStep = step.Value;
        }

        if (goalsJson is not null)
        {
            GoalsJson = goalsJson;
        }

        if (interestsJson is not null)
        {
            InterestsJson = interestsJson;
        }

        if (markCompleted)
        {
            OnboardingStep = OnboardingStep.Completed;
            CompletedAtUtc ??= nowUtc;
        }

        Version++;
    }
}
