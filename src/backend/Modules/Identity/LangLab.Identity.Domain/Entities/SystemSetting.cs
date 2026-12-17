using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Identity.Domain.Entities;

public sealed class SystemSetting
{
    public const int KeyMaxLength = 128;
    public const int CategoryMaxLength = 48;
    public const int TypedValueMaxLength = 2000;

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
