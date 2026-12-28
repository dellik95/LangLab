using LangLab.Identity.Domain.Entities;

namespace LangLab.Identity.Application.Features.SystemOps;

public sealed record SystemSettingDto(
    string Key,
    string Category,
    string DisplayValue,
    bool IsSecret,
    int Version,
    DateTimeOffset UpdatedAtUtc);
public sealed record UpdateSystemSettingRequest(
    string Value,
    int ExpectedVersion,
    string? Category = null,
    bool? IsSecret = null);
public sealed record FeatureFlagDto(
    string Key,
    string Scope,
    string? TargetLanguage,
    bool Enabled,
    string Description,
    int Version,
    DateTimeOffset UpdatedAtUtc);
public sealed record UpdateFeatureFlagRequest(
    bool Enabled,
    int ExpectedVersion,
    string? Description = null);
public sealed record SystemJobRunDto(
    Guid Id,
    string JobType,
    string BusinessKey,
    string Queue,
    string Status,
    int Attempt,
    string? ErrorMessage,
    string TraceId,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset? CompletedAtUtc);
public sealed record RetryJobResultDto(
    Guid JobId,
    string BusinessKey,
    string Status,
    int Attempt,
    bool WasIdempotentNoOp);
