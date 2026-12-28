using LangLab.Knowledge.Contracts;
using LangLab.Knowledge.Domain.Entities;
using LangLab.Content.Contracts;

namespace LangLab.Knowledge.Application.Features.Retrieval;

public static class KnowledgeDocument
{
    public static KnowledgeIndexDocument From(IndexableLesson lesson) =>
        new(lesson.CourseId, lesson.LessonId, lesson.RevisionId, lesson.Language, lesson.Locale,
            lesson.Level, lesson.Visibility, lesson.Title, lesson.Text);

    public static bool MatchesMetadata(this KnowledgeIndexDocument doc, KnowledgeChunk chunk) =>
        chunk.LessonId == doc.LessonId && chunk.CourseId == doc.CourseId && chunk.RevisionId == doc.RevisionId &&
        chunk.TargetLanguage == doc.TargetLanguage && chunk.InstructionLocale == doc.InstructionLocale &&
        chunk.Visibility == doc.Visibility && chunk.Title == doc.Title && chunk.LevelCode == doc.LevelCode;

    public static bool MatchesText(this KnowledgeIndexDocument doc, KnowledgeChunk chunk, HashSet<string> expected) =>
        expected.Contains(chunk.TextHash) &&
        chunk.TextHash == KnowledgeChunker.Fingerprint(doc.TargetLanguage, doc.Title, chunk.ContentText);

    public static HashSet<string> Hashes(this KnowledgeIndexDocument doc, IEnumerable<string> parts) =>
        parts.Select(part => KnowledgeChunker.Fingerprint(doc.TargetLanguage, doc.Title, part))
            .ToHashSet(StringComparer.Ordinal);

    public static bool Complete(this KnowledgeIndexDocument doc, IReadOnlyList<KnowledgeChunk> chunks, HashSet<string> expected) =>
        chunks.Count == expected.Count && chunks.All(c => doc.MatchesMetadata(c) && doc.MatchesText(c, expected))
        && chunks.Select(c => c.TextHash).Distinct().Count() == expected.Count;
}
