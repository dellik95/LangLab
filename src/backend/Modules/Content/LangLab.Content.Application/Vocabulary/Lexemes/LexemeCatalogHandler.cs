using static LangLab.Content.Application.Vocabulary.VocabularyLanguage;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Normalization;

namespace LangLab.Content.Application.Vocabulary.Lexemes;

public sealed class LexemeCatalogHandler(
    ILexemeCatalogRepository repository,
    LanguageNormalizerRegistry normalizerRegistry)
{
    public async Task<IReadOnlyList<LessonLexemeItemDto>> GetCuratedLexemesAsync(
        Guid userId,
        string targetLanguageCode,
        string instructionLocale,
        string? search = null,
        CancellationToken cancellationToken = default)
    {
        var lang = LanguageCode.FromTrusted(NormalizeLanguage(targetLanguageCode));
        var locale = string.IsNullOrWhiteSpace(instructionLocale) ? DefaultLocales.Ukrainian : instructionLocale.Trim().ToLowerInvariant();
        var lexemes = await repository.SearchLexemesAsync(lang, search, limit: 50, cancellationToken);
        var userWords = await repository.GetUserWordsAsync(userId, lang, cancellationToken);
        var savedByLexeme = userWords
            .Where(w => w.LexemeId.HasValue)
            .ToDictionary(w => w.LexemeId!.Value, w => w.Id);

        return lexemes.Select((lex, idx) =>
        {
            var tr = lex.Translations.FirstOrDefault(t => string.Equals(t.InstructionLocale, locale, StringComparison.OrdinalIgnoreCase))
                ?? lex.Translations.FirstOrDefault();
            savedByLexeme.TryGetValue(lex.Id, out var savedId);

            return new LessonLexemeItemDto(
                lex.Id,
                lex.Lemma,
                lex.PartOfSpeech,
                lex.LevelCode,
                lex.PronunciationIpa,
                lex.GrammarAttributesJson,
                tr?.Translation ?? string.Empty,
                tr?.Notes,
                lex.LessonLinks.FirstOrDefault()?.ContextExample ?? string.Empty,
                idx + 1,
                savedId == Guid.Empty ? null : savedId);
        }).ToArray();
    }

    public async Task<IReadOnlyList<AdminLexemeDto>> SearchAdminLexemesAsync(
        string targetLanguageCode,
        string? query,
        CancellationToken cancellationToken = default)
    {
        var lang = LanguageCode.FromTrusted(NormalizeLanguage(targetLanguageCode));
        var lexemes = await repository.SearchLexemesAsync(lang, query, limit: 50, cancellationToken);
        return lexemes.Select(MapAdminLexeme).ToArray();
    }

    public async Task<Outcome<AdminLexemeDto>> CreateAdminLexemeAsync(
        CreateAdminLexemeRequest request,
        CancellationToken cancellationToken = default)
    {
        var langOutcome = LanguageCode.Create(request.TargetLanguage);
        if (langOutcome.Value is DomainFailure langFail)
        {
            return langFail;
        }

        var lang = (LanguageCode)langOutcome.Value;
        var normalizer = normalizerRegistry.Resolve(lang.Value);
        var normalizedLemma = normalizer.Normalize(request.Lemma);
        var pos = string.IsNullOrWhiteSpace(request.PartOfSpeech) ? "phrase" : request.PartOfSpeech.Trim().ToLowerInvariant();

        var existing = await repository.FindLexemeByNormalizedAsync(lang, normalizedLemma, pos, cancellationToken);
        if (existing is not null)
        {
            return (DomainFailure)new ConflictFailure(
                ContentErrorCodes.LexemeDuplicate,
                $"Lexeme '{existing.Lemma}' ({existing.PartOfSpeech}) already exists (id: {existing.Id}). Reuse it instead of creating a duplicate.");
        }

        var createOutcome = Lexeme.Create(
            lang,
            request.Lemma,
            normalizedLemma,
            pos,
            request.LevelCode,
            request.GrammarAttributesJson,
            request.PronunciationIpa);

        if (createOutcome.Value is DomainFailure failure)
        {
            return failure;
        }

        var lexeme = (Lexeme)createOutcome.Value;
        if (!string.IsNullOrWhiteSpace(request.TranslationUk))
        {
            lexeme.UpsertTranslation(DefaultLocales.Ukrainian, request.TranslationUk, request.Notes);
        }

        if (!string.IsNullOrWhiteSpace(request.TranslationEn))
        {
            lexeme.UpsertTranslation(DefaultLocales.English, request.TranslationEn, request.Notes);
        }

        await repository.AddLexemeAsync(lexeme, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        return MapAdminLexeme(lexeme);
    }

    public async Task<Outcome<IReadOnlyList<LessonLexemeItemDto>>> GetAdminLessonLexemesAsync(
        Guid lessonId,
        CancellationToken cancellationToken = default)
    {
        if (!await repository.LessonExistsAsync(lessonId, cancellationToken))
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.LessonNotFound, "Lesson not found.");
        }

        var links = await repository.GetLessonLexemesAsync(lessonId, cancellationToken);
        return links
            .OrderBy(x => x.Link.Position)
            .Select(x =>
            {
                var tr = x.Lexeme.Translations.FirstOrDefault(t => t.InstructionLocale == DefaultLocales.Ukrainian)
                    ?? x.Lexeme.Translations.FirstOrDefault();
                return new LessonLexemeItemDto(
                    x.Lexeme.Id,
                    x.Lexeme.Lemma,
                    x.Lexeme.PartOfSpeech,
                    x.Lexeme.LevelCode,
                    x.Lexeme.PronunciationIpa,
                    x.Lexeme.GrammarAttributesJson,
                    tr?.Translation ?? string.Empty,
                    tr?.Notes,
                    x.Link.ContextExample,
                    x.Link.Position,
                    null);
            })
            .ToArray();
    }

    public async Task<CommandOutcome> ReplaceAdminLessonLexemesAsync(
        Guid lessonId,
        ReplaceLessonLexemesRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!await repository.LessonExistsAsync(lessonId, cancellationToken))
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.LessonNotFound, "Lesson not found.");
        }

        var deduped = request.Items
            .GroupBy(i => i.LexemeId)
            .Select(g => (g.Key, g.First().ContextExample ?? string.Empty))
            .ToArray();

        await repository.ReplaceLessonLexemesAsync(lessonId, deduped, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        return Success.Value;
    }

    private static AdminLexemeDto MapAdminLexeme(Lexeme l) =>
        new(
            l.Id,
            l.TargetLanguage.Value,
            l.Lemma,
            l.NormalizedLemma,
            l.PartOfSpeech,
            l.LevelCode,
            l.GrammarAttributesJson,
            l.PronunciationIpa,
            l.Translations.ToDictionary(t => t.InstructionLocale, t => t.Translation));
}
