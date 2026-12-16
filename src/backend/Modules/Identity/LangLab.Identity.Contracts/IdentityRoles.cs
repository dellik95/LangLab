namespace LangLab.Identity.Contracts;

public static class IdentityRoles
{
    public const string Student = "Student";
    public const string Administrator = "Administrator";
    public const string Editor = "Editor";
    public const string Reviewer = "Reviewer";
    public const string Publisher = "Publisher";
    public const string Support = "Support";

    public static readonly string[] AllStaffRoles =
    [
        Administrator,
        Editor,
        Reviewer,
        Publisher,
        Support
    ];

    public static IReadOnlyList<string> ContentEditors { get; } = [Administrator, Editor, Publisher];
    public static IReadOnlyList<string> ContentReviewers { get; } = [Administrator, Reviewer, Publisher];
    public static IReadOnlyList<string> ContentPublishers { get; } = [Administrator, Publisher];
    public static IReadOnlyList<string> SupportReaders { get; } = [Administrator, Support];

    public static bool IsKnown(string? code) =>
        code is Student or Administrator or Editor or Reviewer or Publisher or Support;
}
