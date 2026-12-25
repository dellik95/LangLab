using System.Text.Json.Serialization;

using LangLab.Content.Application.Features.Curriculum.Import;

namespace LangLab.Content.Infrastructure.Import;

internal sealed partial class LessonAssetsEnricher
{
    private sealed record LexemeCandidate(
        string Lemma,
        string Translation,
        string? Ipa,
        string ContextExample,
        string? Notes);

    private sealed class HandbookDoc
    {
        [JsonPropertyName("schema")]
        public string? Schema { get; init; }

        [JsonPropertyName("sections")]
        public List<HandbookSec>? Sections { get; init; }

        [JsonPropertyName("practice")]
        public HandbookPrac? Practice { get; init; }

        [JsonPropertyName("quiz")]
        public List<HandbookQuiz>? Quiz { get; init; }

        [JsonPropertyName("reviewLists")]
        public List<HandbookReview>? ReviewLists { get; init; }

        [JsonPropertyName("localizations")]
        public Dictionary<string, HandbookDoc>? Localizations { get; init; }
    }

    private sealed class HandbookSec
    {
        [JsonPropertyName("blocks")]
        public List<HandbookBlk>? Blocks { get; init; }

        [JsonPropertyName("letters")]
        public List<HandbookLtr>? Letters { get; init; }
    }

    private sealed class HandbookBlk
    {
        [JsonPropertyName("examples")]
        public List<HandbookEx>? Examples { get; init; }
    }

    private sealed class HandbookEx
    {
        [JsonPropertyName("target")]
        public string? Target { get; init; }

        [JsonPropertyName("translation")]
        public string? Translation { get; init; }

        [JsonPropertyName("ipa")]
        public string? Ipa { get; init; }
    }

    private sealed class HandbookLtr
    {
        [JsonPropertyName("letter")]
        public string? Letter { get; init; }

        [JsonPropertyName("word")]
        public string? Word { get; init; }

        [JsonPropertyName("translation")]
        public string? Translation { get; init; }

        [JsonPropertyName("note")]
        public string? Note { get; init; }
    }

    private sealed class HandbookPrac
    {
        [JsonPropertyName("translations")]
        public List<HandbookPrompt>? Translations { get; init; }

        [JsonPropertyName("gaps")]
        public List<HandbookPrompt>? Gaps { get; init; }
    }

    private sealed class HandbookPrompt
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

    private sealed class HandbookQuiz
    {
        [JsonPropertyName("prompt")]
        public string? Prompt { get; init; }

        [JsonPropertyName("options")]
        public List<string>? Options { get; init; }

        [JsonPropertyName("answer")]
        public int Answer { get; init; }

        [JsonPropertyName("why")]
        public string? Why { get; init; }
    }

    private sealed class HandbookReview
    {
        [JsonPropertyName("title")]
        public string? Title { get; init; }

        [JsonPropertyName("items")]
        public List<HandbookReviewItem>? Items { get; init; }
    }

    private sealed class HandbookReviewItem
    {
        [JsonPropertyName("term")]
        public string? Term { get; init; }

        [JsonPropertyName("meaning")]
        public string? Meaning { get; init; }
    }
}
