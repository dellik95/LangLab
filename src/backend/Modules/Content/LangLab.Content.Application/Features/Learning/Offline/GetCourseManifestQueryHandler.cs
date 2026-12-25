using System.Text.Json;
using LangLab.Content.Domain.Constants;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using static LangLab.Content.Application.Features.Learning.Offline.OfflineSyncRules;

namespace LangLab.Content.Application.Features.Learning.Offline;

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
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.CourseNotFound, "Course not found.");
        }

        if (!HasCourseLevelAccess(source.LevelCode, hasAllLevelsEntitlement))
        {
            return (DomainFailure)new ForbiddenFailure("OFFLINE_ACCESS_DENIED", $"Active subscription required to download level {source.LevelCode} courses offline.");
        }

        var now = clock.UtcNow;
        // All delivered content, including module metadata and locale, but never the issue time.
        var checksum = ComputeSha256(JsonSerializer.Serialize(source));
        // Keep the numeric wire format. Equality is determined by the full checksum.
        // Seven hex digits fit in a positive signed Int32 on every runtime.
        const int versionHexDigits = 7;
        const int hexadecimal = 16;
        const int firstManifestVersion = 1;
        var manifestVersion = Math.Max(firstManifestVersion, Convert.ToInt32(checksum[..versionHexDigits], hexadecimal));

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
            source.Program,
            await repository.LoadTrainerGenerationsAsync(userId, source.PublishedLessons.Select(x => x.LessonId).ToArray(), ct));
    }
}
