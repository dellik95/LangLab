using System.Text.Json;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Features.Curriculum.Cms;
using LangLab.Content.Application.Features.Curriculum.Languages;
using LangLab.Content.Contracts;
using LangLab.Content.Domain.Authoring;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using Xunit;

namespace LangLab.Content.Tests;

public sealed class ContentPublishingAndMediaTests
{
    private sealed class TestClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = now;
    }

    private sealed class FakeLanguageRegistry : ILanguageRegistryReader
    {
        private static readonly LanguageProfileDto[] Profiles =
        [
            new("es", "es-ES", "Español", new Dictionary<string, string> { ["uk"] = "Іспанська", ["en"] = "Spanish" }, true, "CEFR", "Ltr", "#F5A623", ["ñ"], "es-ES-ElviraNeural", "es-ES", "es-default"),
            new("de", "de-DE", "Deutsch", new Dictionary<string, string> { ["uk"] = "Німецька", ["en"] = "German" }, true, "CEFR", "Ltr", "#2B7FFF", ["ä"], "de-DE-KatjaNeural", "de-DE", "de-default")
        ];

        public Task<IReadOnlyList<LanguageProfileDto>> GetActiveLanguagesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<LanguageProfileDto>>(Profiles);

        public Task<LanguageProfileDto?> FindActiveByCodeAsync(string code, CancellationToken cancellationToken = default) =>
            Task.FromResult(Profiles.FirstOrDefault(p => string.Equals(p.Code, code, StringComparison.OrdinalIgnoreCase)));
    }

    private sealed class InMemoryMediaStorage : IMediaStorageService
    {
        private readonly Dictionary<string, byte[]> _store = new(StringComparer.Ordinal);

        public async Task<string> SaveAsync(string storageKey, Stream content, string contentType, CancellationToken cancellationToken = default)
        {
            using var ms = new MemoryStream();
            await content.CopyToAsync(ms, cancellationToken);
            _store[storageKey] = ms.ToArray();
            return storageKey;
        }

        public Task<Stream?> OpenReadAsync(string storageKey, CancellationToken cancellationToken = default) =>
            Task.FromResult<Stream?>(_store.TryGetValue(storageKey, out var bytes) ? new MemoryStream(bytes) : null);

        public Task DeleteAsync(string storageKey, CancellationToken cancellationToken = default)
        {
            _store.Remove(storageKey);
            return Task.CompletedTask;
        }
    }

    internal sealed class FakeCmsRepository : ICmsRepository
    {
        public List<Course> Courses { get; } = [];
        public List<CourseModule> Modules { get; } = [];
        public List<Lesson> Lessons { get; } = [];
        public List<LessonRevision> Revisions { get; } = [];
        public List<MediaAsset> MediaAssets { get; } = [];
        public List<ContentImportJob> ImportJobs { get; } = [];
        public List<ContentIssueReport> IssueReports { get; } = [];
        public List<ContentIssueAttachment> IssueAttachments { get; } = [];

        public Task<(Lesson Lesson, CourseModule Module, Course Course)?> FindLessonWithContextAsync(Guid lessonId, CancellationToken cancellationToken = default)
        {
            var lesson = Lessons.FirstOrDefault(l => l.Id == lessonId);
            if (lesson is null) return Task.FromResult<(Lesson, CourseModule, Course)?>(null);
            var mod = Modules.FirstOrDefault(m => m.Id == lesson.ModuleId);
            if (mod is null) return Task.FromResult<(Lesson, CourseModule, Course)?>(null);
            var course = Courses.FirstOrDefault(c => c.Id == mod.CourseId);
            return Task.FromResult(course is null ? ((Lesson, CourseModule, Course)?)null : (lesson, mod, course));
        }

        public Task<(CourseModule Module, Course Course)?> FindModuleWithCourseAsync(Guid moduleId, CancellationToken cancellationToken = default)
        {
            var mod = Modules.FirstOrDefault(m => m.Id == moduleId);
            if (mod is null) return Task.FromResult<(CourseModule, Course)?>(null);
            var course = Courses.FirstOrDefault(c => c.Id == mod.CourseId);
            return Task.FromResult(course is null ? ((CourseModule, Course)?)null : (mod, course));
        }

        public Task<IReadOnlyList<Lesson>> GetModuleLessonsOrderedAsync(Guid moduleId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Lesson>>(Lessons.Where(l => l.ModuleId == moduleId).OrderBy(l => l.Position).ToList());

        public Task<int> GetNextRevisionNumberAsync(Guid lessonId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Revisions.Where(r => r.LessonId == lessonId).Select(r => r.RevisionNumber).DefaultIfEmpty(0).Max() + 1);

        public Task AddRevisionAsync(LessonRevision revision, CancellationToken cancellationToken = default) { Revisions.Add(revision); return Task.CompletedTask; }
        public Task<IReadOnlyList<LessonRevision>> GetLessonRevisionsAsync(Guid lessonId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<LessonRevision>>(Revisions.Where(r => r.LessonId == lessonId).OrderByDescending(r => r.RevisionNumber).ToList());
        public Task<LessonRevision?> FindRevisionByIdAsync(Guid lessonId, Guid revisionId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Revisions.FirstOrDefault(r => r.LessonId == lessonId && r.Id == revisionId));

        public bool FailMetadataSave { get; set; }
        public bool CommitBeforeFailure { get; set; }
        public Task<bool> IsPersistedAsync(Guid id, CancellationToken ct) =>
            Task.FromResult((!FailMetadataSave || CommitBeforeFailure) && MediaAssets.Any(a => a.Id == id));
        public Task<bool> IsReferencedAsync(string url, CancellationToken ct) =>
            Task.FromResult(Revisions.Any(r => r.ContentJson?.Contains(url) == true));

        public Task AddMediaAssetAsync(MediaAsset asset, CancellationToken cancellationToken = default) { MediaAssets.Add(asset); return Task.CompletedTask; }
        public Task<MediaAsset?> FindMediaAssetByIdAsync(Guid assetId, CancellationToken cancellationToken = default) =>
            Task.FromResult(MediaAssets.FirstOrDefault(a => a.Id == assetId));
        public Task<IReadOnlyList<MediaAsset>> FindMediaAssetsByIdsAsync(IReadOnlyCollection<Guid> assetIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<MediaAsset>>(MediaAssets.Where(a => assetIds.Contains(a.Id)).ToList());
        public Task<(IReadOnlyList<MediaAsset> Items, int TotalCount)> QueryMediaAssetsAsync(string? search, MediaAssetKind? kind, string? language, int page, int pageSize, CancellationToken cancellationToken = default) =>
            Task.FromResult<(IReadOnlyList<MediaAsset>, int)>((MediaAssets, MediaAssets.Count));
        public Task RemoveMediaAssetAsync(MediaAsset asset, CancellationToken cancellationToken = default) { MediaAssets.Remove(asset); return Task.CompletedTask; }

        public Task<Course?> FindCourseTreeByIdAsync(Guid courseId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Courses.FirstOrDefault(c => c.Id == courseId));
        public Task<Course?> FindCourseTreeBySlugAsync(string slug, CancellationToken cancellationToken = default) =>
            Task.FromResult(Courses.FirstOrDefault(c => c.Slug == slug));
        public Task AddCourseAsync(Course course, CancellationToken cancellationToken = default) { Courses.Add(course); return Task.CompletedTask; }
        public Task AddModuleAsync(CourseModule module, CancellationToken cancellationToken = default) { Modules.Add(module); return Task.CompletedTask; }
        public Task AddLessonAsync(Lesson lesson, CancellationToken cancellationToken = default) { Lessons.Add(lesson); return Task.CompletedTask; }
        public Task AddImportJobAsync(ContentImportJob job, CancellationToken cancellationToken = default) { ImportJobs.Add(job); return Task.CompletedTask; }
        public Task<IReadOnlyList<ContentImportJob>> GetRecentImportJobsAsync(int limit, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ContentImportJob>>(ImportJobs.Take(limit).ToList());

        public Task AddIssueReportAsync(ContentIssueReport report, CancellationToken cancellationToken = default) { IssueReports.Add(report); return Task.CompletedTask; }
        public Task<ContentIssueReport?> FindIssueReportByIdAsync(Guid issueId, CancellationToken cancellationToken = default) =>
            Task.FromResult(IssueReports.FirstOrDefault(r => r.Id == issueId));
        public Task AddIssueAttachmentAsync(ContentIssueAttachment attachment, CancellationToken cancellationToken = default) { IssueAttachments.Add(attachment); return Task.CompletedTask; }
        public Task<ContentIssueAttachment?> FindIssueAttachmentByIdAsync(Guid attachmentId, CancellationToken cancellationToken = default) =>
            Task.FromResult(IssueAttachments.FirstOrDefault(a => a.Id == attachmentId));
        public Task<(IReadOnlyList<(ContentIssueReport Report, string LessonTitle, string CourseTitle)> Items, int TotalCount)> QueryIssueReportsAsync(ContentIssueStatus? status, string? targetLanguage, int page, int pageSize, CancellationToken cancellationToken = default)
        {
            var list = IssueReports.Select(r => (r, Lessons.FirstOrDefault(l => l.Id == r.LessonId)?.Title ?? "", Courses.FirstOrDefault()?.Title ?? "")).ToList();
            return Task.FromResult<(IReadOnlyList<(ContentIssueReport, string, string)>, int)>((list, list.Count));
        }

        public Task<ContentHealthSummaryDto> ComputeContentHealthAsync(string? targetLanguage, CancellationToken cancellationToken = default) =>
            Task.FromResult(new ContentHealthSummaryDto(
                targetLanguage, Courses.Count, Lessons.Count,
                Lessons.Count(l => l.Status == PublicationStatus.Draft),
                Lessons.Count(l => l.ReviewStatus == LessonReviewStatus.InReview),
                Lessons.Count(l => l.ReviewStatus == LessonReviewStatus.Approved),
                Lessons.Count(l => l.Status == PublicationStatus.Published),
                Lessons.Count(l => !string.IsNullOrWhiteSpace(l.ContentJson)),
                0,
                IssueReports.Count(r => r.Status == ContentIssueStatus.Open),
                0,
                []));

        public List<CustomBlockTemplate> Templates { get; } = [];
        public Task<IReadOnlyList<CustomBlockTemplate>> GetCustomBlockTemplatesAsync(string? targetLanguage, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CustomBlockTemplate>>(Templates);
        public Task<CustomBlockTemplate?> FindCustomBlockTemplateByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Templates.FirstOrDefault(t => t.Id == id));
        public Task AddCustomBlockTemplateAsync(CustomBlockTemplate template, CancellationToken cancellationToken = default) { Templates.Add(template); return Task.CompletedTask; }
        public Task RemoveCustomBlockTemplateAsync(CustomBlockTemplate template, CancellationToken cancellationToken = default) { Templates.Remove(template); return Task.CompletedTask; }

        public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
            FailMetadataSave ? throw new IOException("Metadata write failed.") : Task.CompletedTask;
        public Task InvalidateCatalogCacheAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    [Fact]
    public async Task LessonCms_SavesBlocksCreatesRevisionsRestoresAndCompletesReviewWorkflow()
    {
        var repo = new FakeCmsRepository();
        var course = (Course)Course.Create((Slug)Slug.Create("es-cms-test").Value!, LanguageCode.FromTrusted("es"), "uk", (Level)Level.Create("CEFR", "A1").Value!, "Spanish A1", "Intro").Value!;
        var mod = (CourseModule)CourseModule.Create(course.Id, "Module 1", "Summary", 1).Value!;
        var lesson = (Lesson)Lesson.Create(mod.Id, (Slug)Slug.Create("l1").Value!, "Lesson 1", "Summary", "Theory", "Examples", 1).Value!;
        repo.Courses.Add(course);
        repo.Modules.Add(mod);
        repo.Lessons.Add(lesson);

        var clock = new TestClock(new DateTimeOffset(2026, 12, 6, 15, 0, 0, TimeSpan.Zero));
        var saveBlocksCommand = new SaveBlocksCommandHandler(repo, clock);
        var getLessonRevisionsQuery = new GetLessonRevisionsQueryHandler(repo);
        var restoreLessonRevisionCommand = new RestoreLessonRevisionCommandHandler(repo, clock);
        var submitForReviewCommand = new SubmitForReviewCommandHandler(repo, clock);
        var approveReviewCommand = new ApproveReviewCommandHandler(repo, clock);
        var publishLessonCommand = new PublishLessonCommandHandler(repo, clock);
        var editorId = Guid.NewGuid();
        var reviewerId = Guid.NewGuid();
        var publisherId = Guid.NewGuid();

        var handbookV1 = """{"schema":"langlab.handbook.v1","sections":[{"id":"s1","title":"Greetings","blocks":[{"type":"theory","text":"Hola!"}]}]}""";
        var firstEdit = new SaveLessonBlocksRequest("Lesson 1 v1", null, "Theory v1", null, handbookV1, "Initial handbook",
            Status: PublicationStatus.Archived, ExpectedVersion: lesson.Version);
        var save1 = await saveBlocksCommand.HandleAsync(lesson.Id, firstEdit, editorId);
        var dto1 = Assert.IsType<LessonCmsDetailDto>(save1.Value);
        Assert.Equal("Lesson 1 v1", dto1.Title);
        Assert.Equal(PublicationStatus.Archived, dto1.Status);
        Assert.Equal("Theory v1", dto1.TheoryText);
        var stale = await saveBlocksCommand.HandleAsync(lesson.Id, firstEdit with { Title = "Stale edit" }, editorId);
        Assert.IsType<ConflictFailure>(Assert.IsType<DomainFailure>(stale.Value).Value);
        Assert.Single(repo.Revisions);

        var handbookV2 = """{"schema":"langlab.handbook.v1","sections":[{"id":"s1","title":"Greetings Updated","blocks":[{"type":"theory","text":"¡Buenos días!"}]}]}""";
        await saveBlocksCommand.HandleAsync(lesson.Id, new SaveLessonBlocksRequest("Lesson 1 v2", null, null, null, handbookV2, "Updated"), editorId);

        var revsOutcome = await getLessonRevisionsQuery.HandleAsync(lesson.Id);
        var revs = Assert.IsAssignableFrom<IReadOnlyList<LessonRevisionDto>>(revsOutcome.Value);
        Assert.Equal(2, revs.Count);

        var rev1 = revs.Single(r => r.RevisionNumber == 1);
        var staleRestore = await restoreLessonRevisionCommand.HandleAsync(lesson.Id, rev1.Id, editorId,
            expectedVersion: dto1.Version);
        Assert.IsType<ConflictFailure>(Assert.IsType<DomainFailure>(staleRestore.Value).Value);
        Assert.Equal(2, repo.Revisions.Count);
        Assert.Equal("Lesson 1 v2", lesson.Title);

        var restored = Assert.IsType<LessonCmsDetailDto>((await restoreLessonRevisionCommand.HandleAsync(lesson.Id, rev1.Id, editorId)).Value);
        Assert.Equal("Lesson 1 v1", restored.Title);

        var inReview = Assert.IsType<LessonCmsDetailDto>((await submitForReviewCommand.HandleAsync(lesson.Id, editorId)).Value);
        Assert.Equal(LessonReviewStatus.InReview, inReview.ReviewStatus);

        var approved = Assert.IsType<LessonCmsDetailDto>((await approveReviewCommand.HandleAsync(lesson.Id, new ReviewDecisionRequest("Looks great!"), reviewerId)).Value);
        Assert.Equal(LessonReviewStatus.Approved, approved.ReviewStatus);

        var stalePublish = await publishLessonCommand.HandleAsync(lesson.Id, publisherId, expectedVersion: inReview.Version);
        Assert.IsType<ConflictFailure>(Assert.IsType<DomainFailure>(stalePublish.Value).Value);
        Assert.Null(lesson.PublishedRevisionId);

        var published = Assert.IsType<LessonCmsDetailDto>((await publishLessonCommand.HandleAsync(lesson.Id, publisherId)).Value);
        Assert.Equal(PublicationStatus.Published, published.Status);
        Assert.NotNull(published.PublishedRevisionId);
    }

    [Fact]
    public async Task MoveLesson_BlocksCrossLanguageMoveWithConflict()
    {
        var repo = new FakeCmsRepository();
        var esCourse = (Course)Course.Create((Slug)Slug.Create("es-c").Value!, LanguageCode.FromTrusted("es"), "uk", (Level)Level.Create("CEFR", "A1").Value!, "ES", "").Value!;
        var deCourse = (Course)Course.Create((Slug)Slug.Create("de-c").Value!, LanguageCode.FromTrusted("de"), "uk", (Level)Level.Create("CEFR", "A1").Value!, "DE", "").Value!;
        var esMod = (CourseModule)CourseModule.Create(esCourse.Id, "ES M1", "", 1).Value!;
        var deMod = (CourseModule)CourseModule.Create(deCourse.Id, "DE M1", "", 1).Value!;
        var esLesson = (Lesson)Lesson.Create(esMod.Id, (Slug)Slug.Create("es-l1").Value!, "ES L1", "", "", "", 1).Value!;
        repo.Courses.AddRange([esCourse, deCourse]);
        repo.Modules.AddRange([esMod, deMod]);
        repo.Lessons.Add(esLesson);

        var handler = new MoveLessonCommandHandler(repo);
        var outcome = await handler.HandleAsync(esLesson.Id, new MoveLessonRequest(deMod.Id));
        var failure = Assert.IsType<DomainFailure>(outcome.Value);
        var conflict = Assert.IsType<ConflictFailure>(failure.Value);
        Assert.Equal(ContentErrorCodes.LessonCrossLanguageMoveForbidden, conflict.Code);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Failed_metadata_acknowledgement_preserves_only_committed_files(bool committed)
    {
        var repo = new FakeCmsRepository { FailMetadataSave = true, CommitBeforeFailure = committed };
        var storage = new InMemoryMediaStorage();
        var handler = new UploadMediaCommandHandler(repo, storage, new TestClock(DateTimeOffset.UtcNow));
        await Assert.ThrowsAsync<IOException>(() => handler.HandleAsync("%PDF-1.4 example"u8.ToArray(),
            "handbook.pdf", "application/pdf", null, "es", null, null, Guid.NewGuid()));
        var asset = Assert.Single(repo.MediaAssets);
        await using var file = await storage.OpenReadAsync(asset.StorageKey);
        Assert.Equal(committed, file != null);
    }

    [Fact]
    public async Task MediaLibrary_AcceptsValidPngAndRejectsSvgScript()
    {
        var repo = new FakeCmsRepository();
        var storage = new InMemoryMediaStorage();
        var handler = new UploadMediaCommandHandler(repo, storage, new TestClock(DateTimeOffset.UtcNow));

        var svgBytes = System.Text.Encoding.UTF8.GetBytes("<svg onload='alert(1)'></svg>");
        var svgOutcome = await handler.HandleAsync(svgBytes, "evil.svg", "image/svg+xml", "bad", "es", null, null, Guid.NewGuid());
        Assert.IsType<DomainFailure>(svgOutcome.Value);

        var pngBytes = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D };
        var pngOutcome = await handler.HandleAsync(pngBytes, "cover.png", "image/png", "Spanish flag", "es", null, null, Guid.NewGuid());
        var asset = Assert.IsType<MediaAssetDto>(pngOutcome.Value);
        Assert.Equal("image/png", asset.MimeType);
        Assert.Equal("Clean", asset.ScanStatus);
        Assert.StartsWith("/api/media/", asset.PublicUrl);

        var stored = Assert.Single(repo.MediaAssets);
        Assert.Equal(Convert.ToBase64String(pngBytes), stored.ImageBase64);
        Assert.Null(await storage.OpenReadAsync(stored.StorageKey));

        var download = await new OpenMediaStreamQueryHandler(repo, storage).HandleAsync(stored.Id);
        var payload = Assert.IsType<ValueTuple<MediaAsset, Stream>>(download.Value);
        await using var stream = payload.Item2;
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer);
        Assert.Equal(pngBytes, buffer.ToArray());
    }

    [Fact]
    public async Task ImportExportAndIssueReports_WorkEndToEnd()
    {
        var repo = new FakeCmsRepository();
        var clock = new TestClock(DateTimeOffset.UtcNow);
        var langValidator = new TargetLanguageValidator(new FakeLanguageRegistry());
        var importExport = new ImportCoursePackageCommandHandler(repo, langValidator, clock);
        var reportLessonIssueCommand = new ReportLessonIssueCommandHandler(repo, clock);
        var updateIssueStatusCommand = new UpdateIssueStatusCommandHandler(repo, clock);
        var getHealthSummaryQuery = new GetHealthSummaryQueryHandler(repo);
        var adminId = Guid.NewGuid();

        var pkg = new CoursePackageDto(
            Schema: "langlab.course-package.v1",
            ExportedAtUtc: clock.UtcNow,
            Slug: "es-imported-course",
            TargetLanguage: "es",
            InstructionLocale: "uk",
            LevelScale: "CEFR",
            LevelCode: "A1",
            Title: "Imported Spanish Course",
            Summary: "Clean summary",
            CoverUrl: null,
            Status: "Draft",
            Modules:
            [
                new CoursePackageModuleDto("Module 1", "Mod summary", 1, "Draft",
                [
                    new CoursePackageLessonDto("hello-world", "Hola Mundo", "Lesson summary", "Theory", "Examples", null, 1, "Draft", true)
                ])
            ]);
        var json = JsonSerializer.Serialize(pkg);

        var dryRun = Assert.IsType<ContentImportResultDto>((await importExport.HandleAsync(new ImportCoursePackageRequest(json, DryRun: true), adminId)).Value);
        Assert.True(dryRun.DryRun);
        Assert.Equal(1, dryRun.ModulesToCreate);
        Assert.Equal(1, dryRun.LessonsToCreate);
        Assert.Empty(repo.Courses);

        var module = pkg.Modules.Single();
        var duplicate = module.Lessons.Single();
        var invalid = pkg with { Modules = [module with { Lessons = [duplicate, duplicate] }] };
        var failed = await importExport.HandleAsync(new ImportCoursePackageRequest(JsonSerializer.Serialize(invalid), false), adminId);
        var result = Assert.IsType<ContentImportResultDto>(failed.Value);
        Assert.Equal("Failed", result.Status);
        Assert.NotEmpty(result.Errors);
        Assert.Empty(repo.Courses);
        Assert.Empty(repo.Lessons);

        var commit = Assert.IsType<ContentImportResultDto>((await importExport.HandleAsync(new ImportCoursePackageRequest(json, DryRun: false), adminId)).Value);
        Assert.Equal("Completed", commit.Status);
        Assert.Single(repo.Courses);
        var lesson = Assert.Single(repo.Lessons);
        Assert.True(lesson.IsDemoPreview);

        var reported = Assert.IsType<ContentIssueReportDto>((await reportLessonIssueCommand.HandleAsync(lesson.Id, new ReportContentIssueRequest("Typo", "Missing accent on está"), Guid.NewGuid())).Value);
        Assert.Equal("Open", reported.Status);

        var resolved = Assert.IsType<ContentIssueReportDto>((await updateIssueStatusCommand.HandleAsync(reported.Id, new UpdateContentIssueStatusRequest("Resolved", "Fixed accent."), adminId)).Value);
        Assert.Equal("Resolved", resolved.Status);

        var health = await getHealthSummaryQuery.HandleAsync("es");
        Assert.Equal(1, health.TotalCourses);
        Assert.Equal(1, health.TotalLessons);
        Assert.Equal(0, health.OpenIssueReports);
    }

    [Fact]
    public async Task UploadIssueAttachment_AndReportIssue_SupportsAnyRasterImageAndRichText()
    {
        var clock = new TestClock(new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero));
        var repo = new FakeCmsRepository();
        var userId = Guid.NewGuid();
        var course = (Course)Course.Create((Slug)Slug.Create("es-attach").Value!, LanguageCode.FromTrusted("es"), "uk", (Level)Level.Create("CEFR", "A1").Value!, "Spanish A1", "Summary").Value!;
        var module = (CourseModule)CourseModule.Create(course.Id, "Module 1", "Summary", 1).Value!;
        var lesson = (Lesson)Lesson.Create(module.Id, (Slug)Slug.Create("lesson-1").Value!, "Greetings", "Summary", "Theory", "Examples", 1).Value!;
        repo.Courses.Add(course);
        repo.Modules.Add(module);
        repo.Lessons.Add(lesson);

        var uploadHandler = new UploadIssueScreenshotCommandHandler(repo, clock);
        var getAttachmentHandler = new GetIssueAttachmentQueryHandler(repo);
        var reportHandler = new ReportLessonIssueCommandHandler(repo, clock);

        // PNG and GIF are both accepted as issue detail images
        byte[] pngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x01];
        byte[] gifBytes = [(byte)'G', (byte)'I', (byte)'F', (byte)'8', (byte)'9', (byte)'a', 0x01, 0x00];
        byte[] pdfBytes = [(byte)'%', (byte)'P', (byte)'D', (byte)'F', (byte)'-', 0x31, 0x2E, 0x34];

        var pngDto = Assert.IsType<ContentIssueAttachmentDto>((await uploadHandler.HandleAsync(lesson.Id, pngBytes, "diagram.png", "image/png", userId)).Value);
        Assert.Equal("image/png", pngDto.MimeType);
        Assert.StartsWith("/api/content/issue-attachments/", pngDto.Url);

        var gifDto = Assert.IsType<ContentIssueAttachmentDto>((await uploadHandler.HandleAsync(lesson.Id, gifBytes, "animation.gif", "image/gif", userId)).Value);
        Assert.Equal("image/gif", gifDto.MimeType);

        // Critical invariant: user issue attachments must NEVER enter the lesson Media Library
        Assert.Empty(repo.MediaAssets);
        Assert.Equal(2, repo.IssueAttachments.Count);

        var servedPng = Assert.IsType<ContentIssueAttachment>((await getAttachmentHandler.HandleAsync(pngDto.MediaId)).Value);
        Assert.Equal(pngBytes, servedPng.ContentBytes);

        // Non-image files (e.g. PDF) are rejected
        var pdfUpload = await uploadHandler.HandleAsync(lesson.Id, pdfBytes, "doc.pdf", "application/pdf", userId);
        Assert.IsType<DomainFailure>(pdfUpload.Value);

        // Oversized files (> 5 MB) are rejected
        var oversized = new byte[5 * 1024 * 1024 + 1];
        oversized[0] = 0x89; oversized[1] = 0x50; oversized[2] = 0x4E; oversized[3] = 0x47;
        var tooLarge = await uploadHandler.HandleAsync(lesson.Id, oversized, "huge.png", "image/png", userId);
        Assert.IsType<DomainFailure>(tooLarge.Value);

        // Report with formatted rich HTML + 2 attached images succeeds and round-trips attachments
        var richDesc = "<p><strong>Accent typo</strong> in <code>está</code>:</p><ul><li>Line 2 missing tilde</li></ul>";
        var reported = Assert.IsType<ContentIssueReportDto>((await reportHandler.HandleAsync(
            lesson.Id,
            new ReportContentIssueRequest("Typo", richDesc, [pngDto.MediaId, gifDto.MediaId]),
            userId)).Value);
        Assert.Equal(richDesc, reported.Description);
        Assert.Equal(2, reported.Attachments!.Count);
        Assert.Equal("diagram.png", reported.Attachments[0].FileName);
        Assert.Equal("animation.gif", reported.Attachments[1].FileName);

        // More than 4 attachments is rejected
        var tooMany = await reportHandler.HandleAsync(
            lesson.Id,
            new ReportContentIssueRequest("Typo", "Too many images", [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()]),
            userId);
        Assert.IsType<DomainFailure>(tooMany.Value);
    }
}
