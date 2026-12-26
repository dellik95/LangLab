using LangLab.Ai.Application.Features.Admin;

namespace LangLab.Ai.Application.Common.Abstractions;

public interface IAiRuntimeCatalog
{
    Task<AdminAiRuntimeDto> GetRuntimeAsync(CancellationToken cancellationToken = default);
}
