using LangLab.Identity.Contracts.Privacy;
using Microsoft.Extensions.Options;

namespace LangLab.Identity.Infrastructure.Retention;

internal sealed class ValidateDataRetentionPolicyOptions : IValidateOptions<DataRetentionPolicyOptions>
{
    public ValidateOptionsResult Validate(string? name, DataRetentionPolicyOptions options)
    {
        var errors = new ValidateOptionsResultBuilder();
        if (options.BatchSize <= 0 || options.PurgeIntervalHours <= 0)
            errors.AddError("Privacy retention batch size and purge interval must be positive.");
        if (options.AiTranslationHistoryDays <= 0 || options.PronunciationAudioDays <= 0
            || options.DataExportArchiveDays <= 0 || options.ExpiredAuthTokensGraceDays < 0
            || options.SecurityAuditLogDays <= 0)
            errors.AddError("Privacy retention periods must be positive and grace days nonnegative.");
        return errors.Build();
    }
}
