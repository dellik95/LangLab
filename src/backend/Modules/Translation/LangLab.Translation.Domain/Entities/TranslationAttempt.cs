using LangLab.Translation.Domain.Constants;

namespace LangLab.Translation.Domain.Entities;

public sealed class TranslationAttempt
{
    private const decimal UnitsPerMillion = 1_000_000m;

    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid? UserId { get; set; }
    public required string Provider { get; init; }
    public string Operation { get; init; } = "plain";
    public string Region { get; init; } = "";
    public string CommandRequestId { get; init; } = "";
    public int? BatchItemIndex { get; init; }
    public DateTimeOffset StartedAtUtc { get; init; }
    public DateTimeOffset? DispatchedAtUtc { get; private set; }
    public DateTimeOffset? FinalizedAtUtc { get; private set; }
    public int Characters { get; init; }
    public string UnitType { get; init; } = TranslationUnitTypes.Utf16Chars;
    public decimal PricePerMillionSnapshot { get; init; }
    public string Currency { get; init; } = TranslationUnitTypes.DefaultCurrency;
    public string Status { get; set; } = TranslationAttemptStatus.Reserved;
    public decimal CostUsd { get; set; }
    public int DurationMs { get; set; }

    public void MarkDispatched(DateTimeOffset now)
    {
        DispatchedAtUtc ??= now;
        if (TranslationAttemptStatus.IsInFlight(Status))
            Status = TranslationAttemptStatus.Dispatched;
    }

    public void Confirm(string status, decimal costUsd, int durationMs, DateTimeOffset now)
    {
        Status = status;
        CostUsd = costUsd;
        DurationMs = Math.Max(0, durationMs);
        FinalizedAtUtc = now;
    }

    public void Reject(string status, int durationMs, DateTimeOffset now)
    {
        Status = status;
        CostUsd = 0m;
        DurationMs = Math.Max(0, durationMs);
        FinalizedAtUtc = now;
    }

    public void MarkUnknown(int durationMs, DateTimeOffset now)
    {
        Status = TranslationAttemptStatus.Unknown;
        if (CostUsd == 0m && PricePerMillionSnapshot > 0m && Characters > 0)
            CostUsd = Characters * PricePerMillionSnapshot / UnitsPerMillion;
        DurationMs = Math.Max(0, durationMs);
        FinalizedAtUtc = now;
    }
}
