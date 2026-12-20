namespace LangLab.Identity.Domain.Constants;

public static class IdentitySchema
{
    public const string Name = "identity";
    public const string MigrationsHistoryTable = "__EFMigrationsHistory";
}

public static class IdentityRoleIds
{
    public static readonly Guid Student = new("01960000-0000-7000-8000-000000000001");
    public static readonly Guid Administrator = new("01960000-0000-7000-8000-000000000002");
    public static readonly Guid Editor = new("01960000-0000-7000-8000-000000000003");
    public static readonly Guid Reviewer = new("01960000-0000-7000-8000-000000000004");
    public static readonly Guid Publisher = new("01960000-0000-7000-8000-000000000005");
    public static readonly Guid Support = new("01960000-0000-7000-8000-000000000006");
}

public static class IdentityRoleNames
{
    public const string StudentDisplayName = "Student";
    public const string AdministratorDisplayName = "Administrator";
    public const string EditorDisplayName = "Content Editor";
    public const string ReviewerDisplayName = "Content Reviewer";
    public const string PublisherDisplayName = "Content Publisher";
    public const string SupportDisplayName = "Customer Support";
}

public static class IdentityLimits
{
    public const int RoleCodeMaxLength = 64;
    public const int RoleNameMaxLength = 128;
    public const int ScopeIdMaxLength = 128;
    public const int PasswordHashMaxLength = 512;
    public const int TokenHashMaxLength = 128;
    public const int DeviceInfoMaxLength = 256;
    public const int TimezoneMaxLength = 64;
    public const int DocumentVersionMaxLength = 32;
    public const int IpHashMaxLength = 128;
    public const int TraceIdMaxLength = 64;
    public const int MaxFailedLoginAttempts = 5;
    public const int LockoutDurationMinutes = 15;
    public const int DefaultDailyGoalPoints = 50;
}

public static class LegalDocumentVersions
{
    public const string CurrentPrivacyVersion = "2026-01";
    public const string CurrentTermsVersion = "2026-01";
    public const int MinimumConsentAgeEu = 16;
}

public static class OnboardingConstants
{
    public static readonly int[] AllowedDailyGoalPoints = [30, 50, 100, 150, 200];
    public static IReadOnlyList<string> SuggestedGoals { get; } = ["travel", "work", "study", "relocation", "culture"];
    public static IReadOnlyList<string> SuggestedInterests { get; } = ["food", "cinema", "tech", "travel", "daily-life", "business"];
    public const string DefaultTimezone = "UTC";
}
