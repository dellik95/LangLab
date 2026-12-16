using System.Text.Json.Serialization;

namespace LangLab.ContentImporter;

public sealed partial class SpanishLessonsAdapter
{
    private sealed record ModuleGrouping(string Key, int Position, string Title, string Summary, int StartUnit, int EndUnit);

    // Output schema: langlab.handbook.v1
    private sealed class CatalogUnitEntry
    {
        [JsonPropertyName("number")]
        public int Number { get; init; }

        [JsonPropertyName("id")]
        public string? Id { get; init; }

        [JsonPropertyName("title")]
        public string Title { get; init; } = string.Empty;

        [JsonPropertyName("intro")]
        public string? Intro { get; init; }

        [JsonPropertyName("place")]
        public string? Place { get; init; }

        [JsonPropertyName("heroImage")]
        public string? HeroImage { get; init; }
    }

    private sealed class CourseUnitDocument
    {
        [JsonPropertyName("id")]
        public string? Id { get; init; }

        [JsonPropertyName("heroImage")]
        public string? HeroImage { get; init; }

        [JsonPropertyName("image")]
        public string? Image { get; init; }

        [JsonPropertyName("sections")]
        public List<CourseSectionEntry>? Sections { get; init; }
    }

    private sealed class CourseSectionEntry
    {
        [JsonPropertyName("id")]
        public string? Id { get; init; }

        [JsonPropertyName("label")]
        public string? Label { get; init; }

        [JsonPropertyName("title")]
        public string? Title { get; init; }

        [JsonPropertyName("description")]
        public string? Description { get; init; }

        [JsonPropertyName("blocks")]
        public List<UnitBlockEntry>? Blocks { get; init; }

        [JsonPropertyName("letters")]
        public List<AlphabetLetterEntry>? Letters { get; init; }

        [JsonPropertyName("words")]
        public List<string>? Words { get; init; }

        [JsonPropertyName("translations")]
        public List<PromptSolutionEntry>? Translations { get; init; }

        [JsonPropertyName("gaps")]
        public List<PromptSolutionEntry>? Gaps { get; init; }

        [JsonPropertyName("lists")]
        public List<ReviewListEntry>? Lists { get; init; }

        [JsonPropertyName("questions")]
        public List<QuizQuestionEntry>? Questions { get; init; }
    }

    private sealed class AlphabetLetterEntry
    {
        [JsonPropertyName("letter")]
        public string? Letter { get; init; }

        [JsonPropertyName("name")]
        public string? Name { get; init; }

        [JsonPropertyName("word")]
        public string? Word { get; init; }

        [JsonPropertyName("translation")]
        public string? Translation { get; init; }

        [JsonPropertyName("note")]
        public string? Note { get; init; }
    }

    private sealed class PromptSolutionEntry
    {
        [JsonPropertyName("prompt")]
        public string? Prompt { get; init; }

        [JsonPropertyName("solution")]
        public string? Solution { get; init; }

        [JsonPropertyName("hint")]
        public string? Hint { get; init; }

        [JsonPropertyName("explanation")]
        public string? Explanation { get; init; }

        [JsonPropertyName("accepted")]
        public List<string>? Accepted { get; init; }
    }

    private sealed class ReviewListEntry
    {
        [JsonPropertyName("title")]
        public string? Title { get; init; }

        [JsonPropertyName("items")]
        public List<ReviewListItemEntry>? Items { get; init; }
    }

    private sealed class ReviewListItemEntry
    {
        [JsonPropertyName("term")]
        public string? Term { get; init; }

        [JsonPropertyName("meaning")]
        public string? Meaning { get; init; }
    }

    private sealed class UnitDetailDocument
    {
        public string? Schema { get; init; }
        public int? Number { get; init; }
        public string? Id { get; init; }

        [JsonPropertyName("place")]
        public string? Place { get; init; }

        [JsonPropertyName("heroImage")]
        public string? HeroImage { get; init; }

        [JsonPropertyName("image")]
        public string? Image { get; init; }

        [JsonPropertyName("estimatedMinutes")]
        public int? EstimatedMinutes { get; init; }

        [JsonPropertyName("xpReward")]
        public int? XpReward { get; init; }

        [JsonPropertyName("objectives")]
        public List<string>? Objectives { get; init; }

        [JsonPropertyName("letters")]
        public List<AlphabetLetterEntry>? Letters { get; init; }

        [JsonPropertyName("blocks")]
        public List<UnitBlockEntry>? Blocks { get; init; }

        [JsonPropertyName("practice")]
        public UnitPracticeEntry? Practice { get; init; }

        [JsonPropertyName("reviewLists")]
        public List<ReviewListEntry>? ReviewLists { get; init; }

        [JsonPropertyName("questions")]
        public List<QuizQuestionEntry>? Questions { get; init; }

        [JsonPropertyName("mission")]
        public UnitMissionEntry? Mission { get; init; }
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed class UnitPracticeEntry
    {
        [JsonPropertyName("words")]
        public List<string>? Words { get; init; }

        [JsonPropertyName("translations")]
        public List<PromptSolutionEntry>? Translations { get; init; }

        [JsonPropertyName("gaps")]
        public List<PromptSolutionEntry>? Gaps { get; init; }
    }

    private sealed class UnitBlockEntry
    {
        [JsonPropertyName("kind")]
        public string? Kind { get; init; }

        [JsonPropertyName("title")]
        public string Title { get; init; } = string.Empty;

        [JsonPropertyName("notes")]
        public List<string>? Notes { get; init; }

        [JsonPropertyName("tables")]
        public List<BlockTableEntry>? Tables { get; init; }

        [JsonPropertyName("examples")]
        public List<List<string>>? Examples { get; init; }

        [JsonPropertyName("dialogue")]
        public List<DialogueLineEntry>? Dialogue { get; init; }

        [JsonPropertyName("callout")]
        public CalloutEntry? Callout { get; init; }

        [JsonPropertyName("media")]
        public BlockMediaEntry? Media { get; init; }
    }

    private sealed class BlockMediaEntry
    {
        [JsonPropertyName("mediaKind")]
        public string? MediaKind { get; init; }

        [JsonPropertyName("url")]
        public string? Url { get; init; }

        [JsonPropertyName("caption")]
        public string? Caption { get; init; }

        [JsonPropertyName("altText")]
        public string? AltText { get; init; }
    }

    private sealed class DialogueLineEntry
    {
        [JsonPropertyName("speaker")]
        public string? Speaker { get; init; }

        [JsonPropertyName("target")]
        public string? Target { get; init; }

        [JsonPropertyName("translation")]
        public string? Translation { get; init; }

        [JsonPropertyName("note")]
        public string? Note { get; init; }
    }

    private sealed class CalloutEntry
    {
        [JsonPropertyName("tone")]
        public string? Tone { get; init; }

        [JsonPropertyName("title")]
        public string? Title { get; init; }

        [JsonPropertyName("body")]
        public string? Body { get; init; }
    }

    private sealed class BlockTableEntry
    {
        [JsonPropertyName("headers")]
        public List<string>? Headers { get; init; }

        [JsonPropertyName("rows")]
        public List<List<string>>? Rows { get; init; }

        [JsonPropertyName("readingColumns")]
        public List<int>? ReadingColumns { get; init; }
    }

    private sealed class QuizQuestionEntry
    {
        [JsonPropertyName("prompt")]
        public string? Prompt { get; init; }

        [JsonPropertyName("options")]
        public List<string>? Options { get; init; }

        [JsonRequired, JsonPropertyName("answer")]
        public int Answer { get; init; }

        [JsonPropertyName("why")]
        public string? Why { get; init; }
    }

    private sealed class UnitMissionEntry
    {
        [JsonPropertyName("title")]
        public string? Title { get; init; }

        [JsonPropertyName("prompt")]
        public string? Prompt { get; init; }

        [JsonPropertyName("criteria")]
        public List<string>? Criteria { get; init; }
    }
}
