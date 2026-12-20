namespace LangLab.Content.Infrastructure.Cms;

public sealed class MediaOptions
{
    public const string SectionName = "Media";
    public string LocalStoragePath { get; init; } = Path.Combine(AppContext.BaseDirectory, "App_Data", "media");
}
