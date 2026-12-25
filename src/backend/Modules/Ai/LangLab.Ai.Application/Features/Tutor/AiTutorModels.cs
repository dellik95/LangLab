using LangLab.Ai.Contracts;

namespace LangLab.Ai.Application.Features.Tutor;

public sealed record TutorAgentOutput(
    string Reply,
    string Explanation,
    IReadOnlyList<TutorCorrectionDto> Corrections,
    IReadOnlyList<string> Tips,
    IReadOnlyList<TutorVocabItemDto> UsefulVocabulary,
    IReadOnlyList<string> FollowUpPrompts);
