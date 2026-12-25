using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Domain.Enums;

namespace LangLab.Ai.Application.Common.Abstractions;

public interface IAiChatProvider
{
    string ProviderName { get; }
    Task<AiProviderResponse<TOutput>> CompleteStructuredAsync<TOutput>(
        AiProviderRequest request,
        CancellationToken cancellationToken = default)
        where TOutput : notnull;
}
