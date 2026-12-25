using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Normalization;
using static LangLab.Content.Application.Features.Learning.Vocabulary.Lexemes.AdminLexemeMapping;

namespace LangLab.Content.Application.Features.Learning.Vocabulary.Lexemes;

public sealed class CreateAdminLexemeCommandHandler(
    ILexemeCatalogRepository repository,
    LanguageNormalizerRegistry normalizerRegistry)
{
    public async Task<Outcome<AdminLexemeDto>> HandleAsync(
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
}
