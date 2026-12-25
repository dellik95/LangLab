using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

internal static class LessonRevisionMapping
{
    public static LessonCmsDetailDto MapLesson(Lesson l) => new(
        l.Id,
        l.ModuleId,
        l.Slug,
        l.Title,
        l.Summary,
        l.TheoryText,
        l.ExamplesText,
        l.ContentJson,
        l.Position,
        l.Status,
        l.ReviewStatus,
        l.ReviewComment,
        l.SubmittedForReviewAtUtc,
        l.ReviewedBy,
        l.ReviewedAtUtc,
        l.PublishedRevisionId,
        l.IsDemoPreview,
        l.Version);

    public static LessonRevisionDto MapRevision(LessonRevision r) => new(
        r.Id,
        r.LessonId,
        r.TargetLanguage,
        r.RevisionNumber,
        r.Title,
        r.Summary,
        r.TheoryText,
        r.ExamplesText,
        r.ContentJson,
        r.ChangeSummary,
        r.IsPublishedSnapshot,
        r.CreatedBy,
        r.CreatedAtUtc);
}
