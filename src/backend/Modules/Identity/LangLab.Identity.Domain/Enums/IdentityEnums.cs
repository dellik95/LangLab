namespace LangLab.Identity.Domain.Enums;

public enum UserStatus
{
    Pending = 0,
    Active = 1,
    Blocked = 2,
    Deleted = 3
}

public enum RoleScopeType
{
    Global = 0,
    Language = 1,
    Course = 2
}

public enum SecurityTokenPurpose
{
    VerifyEmail = 0,
    ResetPassword = 1
}

public enum UiTheme
{
    System = 0,
    Light = 1,
    Dark = 2
}

public enum OnboardingStep
{
    NotStarted = 0,
    Goals = 1,
    Level = 2,
    Interests = 3,
    Plan = 4,
    Completed = 5
}

public enum ConsentDocumentType
{
    Privacy = 0,
    Terms = 1,
    Marketing = 2,
    Voice = 3
}

public enum AuditAction
{
    UserRegistered = 0,
    UserActivated = 1,
    UserBlocked = 2,
    UserUnblocked = 3,
    UserRoleChanged = 4,
    AdminBootstrapped = 5,
    PasswordResetRequested = 6,
    PasswordResetCompleted = 7,
    DataExportRequested = 8,
    AccountDeleted = 9,
    UserPiiViewed = 10,
    UserSessionsRevoked = 11,
    UserPlanChanged = 12,
    ScopedRoleGranted = 13,
    ScopedRoleRevoked = 14,
    MfaEnabled = 15,
    MfaDisabled = 16,
    ExternalLoginLinked = 17,
    ExternalLoginUnlinked = 18,
    SystemSettingChanged = 19,
    FeatureFlagChanged = 20,
    SystemJobRetried = 21,
    TranslationAdministration = 22,
    TranslationChangeCommitted = 23
}

public enum DataRequestType
{
    Export = 0,
    Delete = 1
}

public enum DataRequestStatus
{
    Pending = 0,
    Completed = 1,
    Expired = 2,
    Failed = 3
}
