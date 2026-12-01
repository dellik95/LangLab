namespace LangLab.BuildingBlocks.Infrastructure.Outbox;

public sealed class OutboxMessage
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string Type { get; init; }
    public required string PayloadJson { get; init; }
    public required DateTimeOffset OccurredAtUtc { get; init; }
    public DateTimeOffset? ProcessedAtUtc { get; set; }
    public int RetryCount { get; set; }
    public string? Error { get; set; }
    public string? DedupeKey { get; init; }
}

public sealed class ProcessedMessage
{
    public required Guid MessageId { get; init; }
    public required string HandlerName { get; init; }
    public required DateTimeOffset ProcessedAtUtc { get; init; }
}
