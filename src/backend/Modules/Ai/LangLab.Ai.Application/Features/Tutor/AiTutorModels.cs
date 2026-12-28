using System.ComponentModel;
using LangLab.Ai.Contracts;

namespace LangLab.Ai.Application.Features.Tutor;

public sealed record TutorAgentOutput(
    [property: Description("Natural conversational reply in targetLanguage matched to learner CEFR level.")]
    string Reply,
    [property: Description("Concise coaching explanation written strictly in instructionLocale.")]
    string Explanation,
    [property: Description("Grammar, verb, agreement, or accent fixes for learner errors; empty array if none.")]
    IReadOnlyList<TutorCorrectionDto> Corrections,
    [property: Description("2-3 short coaching tips written strictly in instructionLocale.")]
    IReadOnlyList<string> Tips,
    [property: Description("2-3 useful targetLanguage words or phrases with instructionLocale translations and examples.")]
    IReadOnlyList<TutorVocabItemDto> UsefulVocabulary,
    [property: Description("2-3 natural follow-up reply ideas in targetLanguage.")]
    IReadOnlyList<string> FollowUpPrompts);
