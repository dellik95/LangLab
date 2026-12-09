using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Identity.Domain.Entities;

public sealed class SystemSetting
{
    private SystemSetting() { }

    public string Key { get; private set; } = string.Empty;
    public string Category { get; private set; } = "General";
    public string TypedValue { get; private set; } = string.Empty;
    public bool IsSecret { get; private set; }
    public int Version { get; private set; } = 1;
    public DateTimeOffset UpdatedAtUtc { get; private set; }
    public Guid? UpdatedBy { get; private set; }

    public static SystemSetting Create(
        string key,
        string category,
        string typedValue,
        bool isSecret,
        DateTimeOffset nowUtc,
        Guid? updatedBy = null)
    {
        return new SystemSetting
        {
            Key = key.Trim(),
            Category = category.Trim(),
            TypedValue = typedValue,
            IsSecret = isSecret,
            Version = 1,
            UpdatedAtUtc = nowUtc,
            UpdatedBy = updatedBy
        };
    }

    public void UpdateValue(string newValue, Guid actorId, DateTimeOffset nowUtc)
    {
        TypedValue = newValue;
        Version++;
        UpdatedBy = actorId;
        UpdatedAtUtc = nowUtc;
    }
}

public sealed class FeatureFlag
{
    private FeatureFlag() { }

    public string Key { get; private set; } = string.Empty;
    public string Scope { get; private set; } = "Global";
    public string? TargetLanguage { get; private set; }
    public bool Enabled { get; private set; }
    public string Description { get; private set; } = string.Empty;
    public int Version { get; private set; } = 1;
    public DateTimeOffset UpdatedAtUtc { get; private set; }
    public Guid? UpdatedBy { get; private set; }

    public static FeatureFlag Create(
        string key,
        string scope,
        string? targetLanguage,
        bool enabled,
        string description,
        DateTimeOffset nowUtc,
        Guid? updatedBy = null)
    {
        return new FeatureFlag
        {
            Key = key.Trim(),
            Scope = scope.Trim(),
            TargetLanguage = targetLanguage,
            Enabled = enabled,
            Description = description.Trim(),
            Version = 1,
            UpdatedAtUtc = nowUtc,
            UpdatedBy = updatedBy
        };
    }

    public void Toggle(bool enabled, string? description, Guid actorId, DateTimeOffset nowUtc)
    {
        Enabled = enabled;
        if (!string.IsNullOrWhiteSpace(description))
        {
            Description = description.Trim();
        }
        Version++;
        UpdatedBy = actorId;
        UpdatedAtUtc = nowUtc;
    }
}

public sealed class SystemJobRun : Entity<Guid>
{
    private SystemJobRun() { }

    public string JobType { get; private set; } = string.Empty;
    public string BusinessKey { get; private set; } = string.Empty;
    public string Queue { get; private set; } = "default";
    public string Status { get; private set; } = "Succeeded"; // Queued | Running | Succeeded | Failed
    public int Attempt { get; private set; } = 1;
    public string? ErrorMessage { get; private set; }
    public string TraceId { get; private set; } = string.Empty;
    public DateTimeOffset StartedAtUtc { get; private set; }
    public DateTimeOffset? CompletedAtUtc { get; private set; }

    public static SystemJobRun Create(
        string jobType,
        string businessKey,
        string queue,
        string status,
        int attempt,
        string? errorMessage,
        string traceId,
        DateTimeOffset startedAtUtc,
        DateTimeOffset? completedAtUtc)
    {
        return new SystemJobRun
        {
            Id = Guid.CreateVersion7(),
            JobType = jobType,
            BusinessKey = businessKey,
            Queue = queue,
            Status = status,
            Attempt = attempt,
            ErrorMessage = errorMessage,
            TraceId = traceId,
            StartedAtUtc = startedAtUtc,
            CompletedAtUtc = completedAtUtc
        };
    }

    public void MarkRetried(string traceId, DateTimeOffset nowUtc)
    {
        Attempt++;
        Status = "Succeeded";
        ErrorMessage = null;
        TraceId = traceId;
        CompletedAtUtc = nowUtc;
    }
}
