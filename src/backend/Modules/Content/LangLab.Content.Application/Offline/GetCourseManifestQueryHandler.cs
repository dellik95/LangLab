using System.Text.Json;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using static LangLab.Content.Application.Offline.OfflineSyncRules;

namespace LangLab.Content.Application.Offline;

public sealed class GetCourseManifestQueryHandler(
    IOfflineSyncRepository repository,
    IClock clock)
{
    public async Task<Outcome<OfflineCourseManifestDto>> HandleAsync(
        Guid userId,
        Guid courseId,
        bool hasAllLevelsEntitlement,
        CancellationToken ct = default)
    {
        var source = await repository.LoadCourseForManifestAsync(courseId, ct);
        if (source is null || !source.IsPublished)
        {
            return (DomainFailure)new NotFoundFailure("Course", courseId.ToString());
        }

        if (!HasCourseLevelAccess(source.LevelCode, hasAllLevelsEntitlement))
        {
            return (DomainFailure)new ForbiddenFailure("OFFLINE_ACCESS_DENIED", $"Active subscription required to download level {source.LevelCode} courses offline.");
        }

        var now = clock.UtcNow;
        var manifestVersion = source.PublishedLessons.Count == 0
            ? 1
            : source.PublishedLessons.Sum(l => Math.Max(1, l.RevisionNumber));

        var canonicalPayload = JsonSerializer.Serialize(new
        {
            source.CourseId,
            source.Slug,
            source.LevelCode,
            manifestVersion,
            lessons = source.PublishedLessons.Select(l => new { l.LessonId, l.RevisionNumber, l.Title, l.ContentJson })
        });
        var checksum = ComputeSha256(canonicalPayload);

        return new OfflineCourseManifestDto(
            source.CourseId,
            source.Slug,
            source.Title,
            source.TargetLanguage,
            source.LevelCode,
            manifestVersion,
            checksum,
            now,
            source.PublishedLessons,
            source.Summary,
            source.CoverUrl,
            source.InstructionLocale,
            source.LevelScale,
            source.Program);
    }
}
