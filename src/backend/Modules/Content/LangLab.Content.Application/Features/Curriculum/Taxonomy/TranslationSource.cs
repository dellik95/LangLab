namespace LangLab.Content.Application.Features.Curriculum.Taxonomy;

public sealed record TranslationSource(string Locale, string Title, string Summary, string? Program = null)
{
    public const string Course = "Course";
    public const string Module = "Module";
    public const string Lesson = "Lesson";
    public const string TitleField = "title";
    public const string SummaryField = "summary";
    public const string ProgramField = "program";

    public TranslationFieldPairDto Pair(string type, Guid id, string field, string locale, string? translation)
    {
        var source = field switch
        {
            TitleField => Title,
            SummaryField => Summary,
            ProgramField when type == Course => Program ?? string.Empty,
            _ => throw new ArgumentOutOfRangeException(nameof(field))
        };
        var fallback = string.IsNullOrWhiteSpace(translation);
        return new(type, id, field, Locale, source, locale, translation ?? string.Empty,
            fallback ? source : translation!, fallback);
    }
}
