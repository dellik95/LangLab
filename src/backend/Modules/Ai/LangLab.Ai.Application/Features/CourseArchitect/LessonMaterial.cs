using System.Text.Json;
using LangLab.Ai.Contracts;

namespace LangLab.Ai.Application.Features.CourseArchitect;

internal sealed record BilingualExample(string Target, string Translation);
internal sealed record LessonTopic(string Heading, string Rule, BilingualExample[] Examples, string[]? Headers, string[][]? Rows);
internal sealed record DialogueTurn(string Speaker, string Target, string Translation);
internal sealed record AnsweredExercise(string Prompt, string Solution);
internal sealed record QuizItem(string Prompt, string[] Options, int Answer, string Why);

internal sealed record LessonMaterial(string Title, string Summary, int EstimatedMinutes, string[] Objectives,
    LessonTopic[] Topics, DialogueTurn[]? Dialogue, AnsweredExercise[] Gaps, AnsweredExercise[] Translations,
    QuizItem[] Quiz, string Mission)
{
    private static bool Present(string? text) => !string.IsNullOrWhiteSpace(text);
    private static bool Answered(AnsweredExercise[]? exercises) => exercises is { Length: > 0 }
        && exercises.All(e => e is not null && Present(e.Prompt) && Present(e.Solution));

    public bool IsComplete() => Present(Summary) && Topics is { Length: > 0 }
        && Topics.All(t => t is not null && Present(t.Heading) && Present(t.Rule) && t.Examples is { Length: > 0 }
            && t.Examples.All(e => e is not null && Present(e.Target) && Present(e.Translation)))
        && Answered(Gaps) && Answered(Translations) && Quiz is { Length: > 0 }
        && Quiz.All(q => q is not null && Present(q.Prompt) && q.Options is { Length: >= 2 } && q.Options.All(Present)
            && q.Answer >= 0 && q.Answer < q.Options.Length && Present(q.Why)) && Present(Mission);

    public AiBlueprintLessonDraft ToHandbook(string title, string level, string locale, string source)
    {
        var sourceTables = HandbookTable.ReadMarkdown(source).ToArray();
        var sections = new List<HandbookSection>();
        foreach (var topic in Topics)
        {
            var n = sections.Count + 1;
            var tables = topic.Headers is { Length: > 0 } && topic.Rows is { Length: > 0 }
                ? new[] { HandbookTable.FromGenerated(topic.Headers, topic.Rows, sourceTables) } : [];
            var block = new HandbookBlock($"b{n}", "theory", topic.Heading, [topic.Rule], topic.Examples, tables, []);
            sections.Add(new($"s{n}", n.ToString(), topic.Heading, "", [block]));
        }
        var dialogue = Dialogue?.Where(d => d is not null && Present(d.Target) && Present(d.Translation)).ToArray();
        if (dialogue is { Length: > 0 })
        {
            var heading = locale == "en" ? "Dialogue" : "Діалог";
            var block = new HandbookBlock("conversation", "dialogue", heading, [], [], [], dialogue);
            sections.Add(new("dialogue", (sections.Count + 1).ToString(), heading, "", [block]));
        }
        var examples = Topics.SelectMany(t => t.Examples).ToArray();
        var handbook = new LessonHandbook("langlab.handbook.v1", level, Math.Max(1, EstimatedMinutes),
            60, Objectives ?? [], sections, new(examples.Select(e => e.Target).Distinct().ToArray(), Gaps, Translations),
            Quiz, [], new(locale == "en" ? "Your task" : "Самостійна робота", Mission, []));
        return new(title, Summary, JsonSerializer.Serialize(handbook, JsonSerializerOptions.Web),
            string.Join("\n", Topics.Select(t => t.Rule)), string.Join("\n", examples.Select(e => $"{e.Target} — {e.Translation}")));
    }
}
