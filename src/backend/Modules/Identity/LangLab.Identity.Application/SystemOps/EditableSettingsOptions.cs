namespace LangLab.Identity.Application.SystemOps;

public sealed class EditableSettingsOptions
{
    public const string SectionName = "Administration:EditableSettings";
    public string[] Keys { get; init; } = [];

    public bool Contains(string key) => Keys.Contains(key.Trim(), StringComparer.OrdinalIgnoreCase);
}
