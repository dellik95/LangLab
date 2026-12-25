namespace LangLab.Placement.Domain.Constants;

public static class PlacementSchema
{
    public const string Name = "placement";
    public const string MigrationsHistoryTable = "__EFMigrationsHistory";
}

public static class PlacementErrorCodes
{
    public const string PlacementAttemptNotFound = "content.placement.not_found";
    public const string PlacementAttemptForbidden = "content.placement.forbidden";
    public const string PlacementAlreadyCompleted = "content.placement.already_completed";
    public const string LanguageDisabled = "content.language.disabled";
}
