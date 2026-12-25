using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Domain.Enums;

namespace LangLab.Ai.Application.Common.Abstractions;

public sealed class AiProviderException(
    AiProviderErrorKind kind,
    string message,
    int? retryAfterSeconds = null,
    Exception? innerException = null,
    string? detailCategory = null) : Exception(message, innerException)
{
    public AiProviderErrorKind Kind { get; } = kind;
    public int? RetryAfterSeconds { get; } = retryAfterSeconds;
    public string? DetailCategory { get; } = detailCategory;
}
