using LangLab.Ai.Contracts;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Application.Features.Curriculum.Languages;
using LangLab.Content.Domain.Authoring;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

public sealed class GenerateLessonBlocksCommandHandler(
    IAiCourseArchitect aiCourseArchitect,
    TargetLanguageValidator languageValidator)
{
    public async Task<Outcome<GenerateLessonBlocksResponseDto>> HandleAsync(
        Guid userId,
        GenerateLessonBlocksRequestDto request,
        string traceId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.TopicOrTitle))
        {
            return (DomainFailure)ValidationFailure.ForField("topicOrTitle", "Topic or lesson title is required.");
        }

        if (string.IsNullOrWhiteSpace(request.SourceText))
        {
            return (DomainFailure)ValidationFailure.ForField("sourceText", "Source notes or material are required.");
        }

        var langOutcome = await languageValidator.ValidateActiveLanguageAsync(request.TargetLanguage, cancellationToken);
        if (langOutcome.Value is DomainFailure langFailure)
        {
            return langFailure;
        }

        try
        {
            var res = await aiCourseArchitect.GenerateLessonHandbookAsync(
                new AiLessonHandbookRequest(
                    RequestedByUserId: userId,
                    TopicOrTitle: request.TopicOrTitle.Trim(),
                    SourceText: request.SourceText.Trim(),
                    TargetLanguage: request.TargetLanguage.Trim().ToLowerInvariant(),
                    InstructionLocale: string.Equals(request.InstructionLocale, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "uk",
                    LevelCode: string.IsNullOrWhiteSpace(request.LevelCode) ? "A1" : request.LevelCode.Trim().ToUpperInvariant(),
                    TargetAudience: TargetAudiences.Normalize(request.TargetAudience),
                    PedagogicalStyle: PedagogicalStyles.Normalize(request.PedagogicalStyle),
                    ExistingHandbookJson: request.ExistingHandbookJson,
                    TraceId: traceId,
                    ModuleTitle: request.ModuleTitle,
                    LessonFocus: request.LessonFocus),
                cancellationToken);

            return new GenerateLessonBlocksResponseDto(
                res.Title,
                res.Summary,
                res.ContentJson,
                res.TheoryText,
                res.ExamplesText,
                res.ProviderName,
                res.ModelName);
        }
        catch (InvalidOperationException ex)
        {
            return (DomainFailure)ValidationFailure.ForField("aiGeneration", ex.Message);
        }
    }
}
