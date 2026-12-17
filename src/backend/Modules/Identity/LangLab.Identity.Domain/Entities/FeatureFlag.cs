using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Identity.Domain.Entities;

public sealed class FeatureFlag
{
    public const int DescriptionMaxLength = 400;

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
