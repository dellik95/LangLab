using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using static LangLab.Ai.Application.Tutor.TutorConversationMapping;

namespace LangLab.Ai.Application.Tutor;

public sealed class CreateConversationCommandHandler(
    IAiTutorRepository repository,
    IClock clock)
{
    private static readonly HashSet<string> SupportedModes = new(StringComparer.OrdinalIgnoreCase)
    {
        "practice",
        "grammar",
        "conversation",
        "correction"
    };

    private static readonly HashSet<string> SupportedLevels = new(StringComparer.OrdinalIgnoreCase)
    {
        "A1", "A2", "B1", "B2", "C1", "C2"
    };

    private static readonly HashSet<string> SupportedTargetLanguages = new(StringComparer.OrdinalIgnoreCase)
    {
        "es"
    };

    private static readonly HashSet<string> SupportedInstructionLocales = new(StringComparer.OrdinalIgnoreCase)
    {
        "uk", "en"
    };

    public async Task<Outcome<AiConversationSummaryDto>> HandleAsync(
        Guid userId,
        CreateAiConversationRequest request,
        CancellationToken cancellationToken = default)
    {
        var targetLang = NormalizeOrDefault(request.TargetLanguage, "es");
        var instructionLocale = NormalizeOrDefault(request.InstructionLocale, "uk");
        var levelCode = NormalizeOrDefault(request.LevelCode, "A2").ToUpperInvariant();
        var mode = NormalizeOrDefault(request.Mode, "practice");

        if (!SupportedTargetLanguages.Contains(targetLang))
        {
            return (DomainFailure)ValidationFailure.ForField(
                "targetLanguage",
                $"Unsupported target language '{targetLang}'.",
                AiErrorCodes.InvalidLanguagePair);
        }

        if (!SupportedInstructionLocales.Contains(instructionLocale))
        {
            instructionLocale = "uk";
        }

        if (!SupportedLevels.Contains(levelCode))
        {
            levelCode = "A2";
        }

        if (!SupportedModes.Contains(mode))
        {
            return (DomainFailure)ValidationFailure.ForField(
                "mode",
                $"Unsupported tutor mode '{mode}'. Supported: practice, grammar, conversation, correction.");
        }

        var defaultTitle = instructionLocale == "uk"
            ? mode switch
            {
                "grammar" => $"Граматика · {levelCode}",
                "conversation" => $"Жива розмова · {levelCode}",
                "correction" => $"Розбір помилок · {levelCode}",
                _ => $"Практика з AI · {levelCode}"
            }
            : mode switch
            {
                "grammar" => $"Grammar Coach · {levelCode}",
                "conversation" => $"Free Conversation · {levelCode}",
                "correction" => $"Mistake Review · {levelCode}",
                _ => $"AI Practice · {levelCode}"
            };

        var title = string.IsNullOrWhiteSpace(request.Title)
            ? defaultTitle
            : request.Title.Trim();
        if (title.Length > AiLimits.TutorTitleMaxLength)
        {
            title = title[..AiLimits.TutorTitleMaxLength];
        }

        var nowUtc = clock.UtcNow;
        var conversation = AiConversation.Create(
            userId,
            targetLang,
            instructionLocale,
            levelCode,
            mode,
            title,
            nowUtc);

        await repository.AddConversationAsync(conversation, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        return MapSummary(conversation);
    }

    private static string NormalizeOrDefault(string? value, string fallback) =>
        string.IsNullOrWhiteSpace(value) ? fallback : value.Trim().ToLowerInvariant();
}
