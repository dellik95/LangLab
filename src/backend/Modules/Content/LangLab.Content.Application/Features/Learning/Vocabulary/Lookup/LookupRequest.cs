namespace LangLab.Content.Application.Features.Learning.Vocabulary.Lookup;

public sealed record LookupRequest(string? Language, string? Term, string? Context, Guid? LessonId, string? Locale,
    int? LessonVersion = null, bool UseAiContext = false)
{
    public const string InvalidTermCode = "vocabulary.invalid_lookup_term";

    public bool HasValidTerm() => Term?.Trim().Length is > 0 and <= 160;
}
