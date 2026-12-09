namespace LangLab.Identity.Contracts.Privacy;

public sealed class DataRetentionPolicyOptions
{
    public const string SectionName = "Privacy:Retention";

    public int AiTranslationHistoryDays { get; set; } = 180;
    public int PronunciationAudioDays { get; set; } = 30;
    public int DataExportArchiveDays { get; set; } = 7;
    public int ExpiredAuthTokensGraceDays { get; set; } = 7;
    public int SecurityAuditLogDays { get; set; } = 365;
    public int PurgeIntervalHours { get; set; } = 24;
    public int BatchSize { get; set; } = 500;
}

public sealed record DataPurgeResult(
    string ModuleName,
    int RecordsDeleted,
    int RecordsAnonymized);

public sealed record UserDataExportSection(
    string ModuleName,
    object Data);

public sealed record UserDeletionResult(
    string ModuleName,
    int RecordsDeleted,
    int RecordsAnonymized);

public interface IDataRetentionHandler
{
    string ModuleName { get; }

    Task<DataPurgeResult> PurgeExpiredDataAsync(
        DataRetentionPolicyOptions policy,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default);

    Task<UserDataExportSection> ExportUserDataAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<UserDeletionResult> DeleteOrAnonymizeUserDataAsync(
        Guid requestId,
        Guid userId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default);
}
