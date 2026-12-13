using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Domain.Entities;

public sealed class XpTransaction : Entity<Guid>, ILanguageScoped
{
    private XpTransaction() { }

    public Guid UserId { get; private set; }
    public LanguageCode TargetLanguage { get; private set; }
    public XpEventType EventType { get; private set; }
    public int RuleVersion { get; private set; } = XpRulesV1.RuleVersion;
    public int Delta { get; private set; }
    public string EventKey { get; private set; } = string.Empty;
    public DateOnly LocalDate { get; private set; }
    public string Timezone { get; private set; } = "UTC";
    public DateTimeOffset OccurredAtUtc { get; private set; }

    public static XpTransaction Create(
        Guid userId,
        LanguageCode targetLanguage,
        XpEventType eventType,
        int delta,
        string eventKey,
        DateOnly localDate,
        string timezone,
        DateTimeOffset occurredAtUtc) => new()
    {
        Id = Guid.CreateVersion7(),
        UserId = userId,
        TargetLanguage = targetLanguage,
        EventType = eventType,
        RuleVersion = XpRulesV1.RuleVersion,
        Delta = Math.Max(0, delta),
        EventKey = eventKey.Trim(),
        LocalDate = localDate,
        Timezone = string.IsNullOrWhiteSpace(timezone) ? "UTC" : timezone.Trim(),
        OccurredAtUtc = occurredAtUtc
    };
}
