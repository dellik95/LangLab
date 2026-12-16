using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using LangLab.BuildingBlocks.Domain.Constants;

namespace LangLab.ContentImporter;

public sealed partial class SpanishLessonsAdapter
{
    private sealed record HandbookDocument(
        string Schema,
        string Location,
        int EstimatedMinutes,
        int XpReward,
        IReadOnlyList<string> Objectives,
        IReadOnlyList<HandbookSection> Sections,
        HandbookPractice? Practice,
        IReadOnlyList<HandbookQuizQuestion> Quiz,
        IReadOnlyList<HandbookReviewList> ReviewLists,
        HandbookMission? Mission,
        string? HeroImageUrl = null,
        IReadOnlyDictionary<string, HandbookLocalizedDocument>? Localizations = null);

    private sealed record HandbookLocalizedDocument(
        string Location,
        IReadOnlyList<string> Objectives,
        IReadOnlyList<HandbookSection> Sections,
        HandbookPractice? Practice,
        IReadOnlyList<HandbookQuizQuestion> Quiz,
        IReadOnlyList<HandbookReviewList> ReviewLists,
        HandbookMission? Mission);

    private sealed record HandbookSection(
        string Id,
        string Label,
        string Title,
        string Description,
        IReadOnlyList<HandbookBlock> Blocks,
        IReadOnlyList<HandbookAlphabetLetter>? Letters);

    private sealed record HandbookBlock(
        string? Kind,
        string Title,
        IReadOnlyList<string> Notes,
        IReadOnlyList<HandbookTable>? Tables,
        IReadOnlyList<HandbookExample>? Examples,
        IReadOnlyList<HandbookDialogueLine>? Dialogue,
        HandbookCallout? Callout,
        HandbookMedia? Media = null);

    private sealed record HandbookMedia(
        string MediaKind,
        string Url,
        string? Caption,
        string? AltText);

    private sealed record HandbookDialogueLine(
        string Speaker,
        string Target,
        string Translation,
        string? Note);

    private sealed record HandbookCallout(
        string Tone,
        string Title,
        string Body);

    private sealed record HandbookTable(
        IReadOnlyList<string> Headers,
        IReadOnlyList<IReadOnlyList<string>> Rows,
        IReadOnlyList<int>? ReadingColumns);

    private sealed record HandbookExample(
        string Target,
        string Translation,
        string? Phonetics,
        string? Ipa);

    private sealed record HandbookAlphabetLetter(
        string Letter,
        string Name,
        string Word,
        string Translation,
        string Note);

    private sealed record HandbookPractice(
        IReadOnlyList<string> Words,
        IReadOnlyList<HandbookPromptExercise> Translations,
        IReadOnlyList<HandbookPromptExercise> Gaps);

    private sealed record HandbookPromptExercise(
        string Prompt,
        string Solution,
        string? Hint = null,
        string? Explanation = null,
        IReadOnlyList<string>? Accepted = null);

    private sealed record HandbookQuizQuestion(
        string Prompt,
        IReadOnlyList<string> Options,
        int Answer,
        string Why);

    private sealed record HandbookReviewList(string Title, IReadOnlyList<HandbookChecklistItem> Items);

    private sealed record HandbookChecklistItem(string Term, string Meaning);

    private sealed record HandbookMission(string Title, string Prompt, IReadOnlyList<string> Criteria);

    // Input JSON contracts for Spanish-Lessons source files
}
