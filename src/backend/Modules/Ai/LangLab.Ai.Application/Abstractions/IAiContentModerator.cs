using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Domain.Enums;

namespace LangLab.Ai.Application.Abstractions;

public interface IAiContentModerator
{
    Task<ModerationDecision> ModerateInputAsync(string text, string instructionLocale, CancellationToken cancellationToken = default);
    Task<ModerationDecision> ModerateOutputAsync(string text, string instructionLocale, CancellationToken cancellationToken = default);
}
