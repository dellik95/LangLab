using LangLab.Ai.Domain.Constants;

namespace LangLab.Ai.Domain.Entities;

public sealed class TranslationAttempt
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid? UserId { get; set; }
    public required string Provider { get; init; }
    public DateTimeOffset StartedAtUtc { get; init; }
    public int Characters { get; init; }
    public string Status { get; set; } = TranslationAttemptStatus.Pending;
    public decimal CostUsd { get; set; }
    public int DurationMs { get; set; }
}
