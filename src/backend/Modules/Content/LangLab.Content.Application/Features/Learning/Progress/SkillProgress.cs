using System.Text.Json;
using LangLab.Content.Domain.Constants;
using static LangLab.Content.Application.Features.Curriculum.Handbooks.HandbookJson;

namespace LangLab.Content.Application.Features.Learning.Progress;

internal static class SkillProgress
{
    private static readonly (string Skill, string[] Kinds)[] Skills =
    [
        ("reading", ["dialogue", "reading", "culture", "intro", "theory"]),
        ("writing", ["sentenceBuilder", "sentence-builder", "writing", "fillBlank", "translations", "mission"]),
        ("grammar", ["grammar", "grammar-table", "table", "rule", "pronunciation", "alphabet"]),
        ("vocabulary", ["vocabulary", "flashcards", "phrasebook"]),
        ("listening", ["audio", "dialogue", "pronunciation", "alphabet", "listening"]),
        ("practice", ["quiz", "wordMatch", "word-match", "sentenceBuilder", "practice"])
    ];

    internal static IReadOnlyList<SkillProgressDto> Calculate(IReadOnlyList<ProgressLesson> lessons)
    {
        var sources = lessons.Select(lesson => (Lesson: lesson, Kinds: ReadKinds(lesson.Lesson.ContentJson))).ToArray();
        return Skills.Select(skill =>
        {
            var matching = sources.Where(source => source.Kinds.Overlaps(skill.Kinds)).Select(source => source.Lesson).ToArray();
            if (matching.Length == 0) return new SkillProgressDto(skill.Skill, 0, 0, 0);

            var average = matching.Average(lesson => lesson.IsCompleted ? ContentLimits.MaxProgressPercent : lesson.ProgressPercent);
            return new SkillProgressDto(skill.Skill, (int)Math.Round(average, MidpointRounding.AwayFromZero),
                matching.Count(lesson => lesson.IsCompleted), matching.Length);
        }).ToArray();
    }

    private static HashSet<string> ReadKinds(string? json)
    {
        var kinds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(json)) return kinds;
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            foreach (var section in Items(root, "sections"))
            {
                AddKind(section);
                foreach (var block in Items(section, "blocks")) AddKind(block);
                if (Items(section, "letters").Any()) kinds.Add("alphabet");
            }

            if (Items(root, "quiz").Any()) kinds.Add("quiz");
            if (Property(root, "mission").ValueKind == JsonValueKind.Object) kinds.Add("mission");
            var practice = Property(root, "practice");
            if (Items(practice, "translations").Any()) kinds.Add("translations");
            if (kinds.Contains("translations") || Items(practice, "gaps").Any() || Items(practice, "words").Any())
                kinds.Add("practice");
        }
        catch (JsonException)
        {
            // A lesson without a readable handbook has no skill evidence.
        }
        return kinds;

        void AddKind(JsonElement item)
        {
            if (Text(item, "kind") is { Length: > 0 } kind) kinds.Add(kind);
            if (Text(item, "type") is { Length: > 0 } type) kinds.Add(type);
        }
    }
}
