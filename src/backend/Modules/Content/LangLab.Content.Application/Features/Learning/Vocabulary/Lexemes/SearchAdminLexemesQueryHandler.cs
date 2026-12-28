using static LangLab.Content.Application.Features.Learning.Vocabulary.VocabularyLanguage;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using static LangLab.Content.Application.Features.Learning.Vocabulary.Lexemes.AdminLexemeMapping;

namespace LangLab.Content.Application.Features.Learning.Vocabulary.Lexemes;

public sealed class SearchAdminLexemesQueryHandler(ILexemeCatalogRepository repository)
{
    public async Task<IReadOnlyList<AdminLexemeDto>> HandleAsync(
        string targetLanguageCode,
        string? query,
        CancellationToken cancellationToken = default)
    {
        var lang = LanguageCode.FromTrusted(NormalizeLanguage(targetLanguageCode));
        var lexemes = await repository.SearchLexemesAsync(lang, query, limit: 50, cancellationToken);
        return lexemes.Select(MapAdminLexeme).ToArray();
    }
}
