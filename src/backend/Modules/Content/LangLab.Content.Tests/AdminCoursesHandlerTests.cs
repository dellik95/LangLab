using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Features.Curriculum.AdminCourses;
using LangLab.Content.Application.Features.Curriculum.Languages;
using LangLab.Content.Contracts;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using Xunit;

namespace LangLab.Content.Tests;

public sealed class AdminCoursesHandlerTests
{
    private static readonly LanguageProfileDto SpanishProfile = new(
        SpanishLanguageSeed.Code,
        SpanishLanguageSeed.DefaultVariant,
        SpanishLanguageSeed.NativeName,
        new Dictionary<string, string> { [DefaultLocales.Ukrainian] = "Іспанська", [DefaultLocales.English] = "Spanish" },
        true,
        SpanishLanguageSeed.LevelScale,
        "ltr",
        SpanishLanguageSeed.AccentColor,
        ["ñ", "á", "é", "í", "ó", "ú", "ü", "¿", "¡"],
        SpanishLanguageSeed.TtsVoice,
        SpanishLanguageSeed.SttLocale,
        SpanishLanguageSeed.NormalizationProfile);

    [Fact]
    public async Task CreateAsync_ValidSpanishCourse_CreatesDraftAndInvalidatesCache()
    {
        var repo = new InMemoryAdminContentRepository();
        var handler = new CreateAdminCourseCommandHandler(repo, new TargetLanguageValidator(new FakeLanguageRegistry([SpanishProfile])));

        var outcome = await handler.HandleAsync(new CreateCourseRequest(
            "spanish-a1-basics",
            DefaultLocales.Spanish,
            DefaultLocales.Ukrainian,
            DefaultLocales.CefrScale,
            "A1",
            "Іспанська A1",
            "Базовий курс іспанської."));

        var created = Assert.IsType<AdminCourseDetailDto>(outcome.Value);
        Assert.Equal("spanish-a1-basics", created.Slug);
        Assert.Equal(DefaultLocales.Spanish, created.TargetLanguage);
        Assert.Equal(PublicationStatus.Draft, created.Status);
        Assert.Equal(1, created.Version);
        Assert.Equal(1, repo.CacheInvalidations);
    }

    [Fact]
    public async Task CreateAsync_DisabledTargetLanguage_ReturnsValidationFailure()
    {
        var repo = new InMemoryAdminContentRepository();
        var handler = new CreateAdminCourseCommandHandler(repo, new TargetLanguageValidator(new FakeLanguageRegistry([SpanishProfile])));

        var outcome = await handler.HandleAsync(new CreateCourseRequest(
            "french-a1",
            "fr",
            DefaultLocales.English,
            DefaultLocales.CefrScale,
            "A1",
            "French A1",
            "Intro"));

        var failure = Assert.IsType<DomainFailure>(outcome.Value);
        var validation = Assert.IsType<ValidationFailure>(failure.Value);
        Assert.Equal(ContentErrorCodes.LanguageDisabled, validation.Code);
    }

    [Fact]
    public async Task CreateAsync_DuplicateSlug_ReturnsConflict()
    {
        var repo = new InMemoryAdminContentRepository();
        var handler = new CreateAdminCourseCommandHandler(repo, new TargetLanguageValidator(new FakeLanguageRegistry([SpanishProfile])));

        await handler.HandleAsync(new CreateCourseRequest(
            "spanish-a1",
            DefaultLocales.Spanish,
            DefaultLocales.English,
            DefaultLocales.CefrScale,
            "A1",
            "Spanish A1",
            "Intro"));

        var duplicateOutcome = await handler.HandleAsync(new CreateCourseRequest(
            "spanish-a1",
            DefaultLocales.Spanish,
            DefaultLocales.English,
            DefaultLocales.CefrScale,
            "A2",
            "Spanish A1 Duplicate",
            "Intro 2"));

        var failure = Assert.IsType<DomainFailure>(duplicateOutcome.Value);
        var conflict = Assert.IsType<ConflictFailure>(failure.Value);
        Assert.Equal(ContentErrorCodes.CourseDuplicateSlug, conflict.Code);
    }

    [Fact]
    public async Task UpdateAsync_StaleExpectedVersion_ReturnsConflict()
    {
        var repo = new InMemoryAdminContentRepository();
        var createAdminCourseCommand = new CreateAdminCourseCommandHandler(repo, new TargetLanguageValidator(new FakeLanguageRegistry([SpanishProfile])));
        var updateAdminCourseCommand = new UpdateAdminCourseCommandHandler(repo);

        var createOutcome = await createAdminCourseCommand.HandleAsync(new CreateCourseRequest(
            "spanish-a2",
            DefaultLocales.Spanish,
            DefaultLocales.Ukrainian,
            DefaultLocales.CefrScale,
            "A2",
            "Іспанська A2",
            "Опис"));
        var created = Assert.IsType<AdminCourseDetailDto>(createOutcome.Value);

        var firstUpdate = await updateAdminCourseCommand.HandleAsync(created.Id, new UpdateCourseRequest(
            "Іспанська A2 Оновлено",
            "Новий опис",
            DefaultLocales.CefrScale,
            "A2",
            DefaultLocales.Ukrainian,
            null,
            created.Version));
        var updated = Assert.IsType<AdminCourseDetailDto>(firstUpdate.Value);
        Assert.Equal(2, updated.Version);

        var staleUpdate = await updateAdminCourseCommand.HandleAsync(created.Id, new UpdateCourseRequest(
            "Stale",
            "Stale",
            DefaultLocales.CefrScale,
            "A2",
            DefaultLocales.Ukrainian,
            null,
            created.Version));

        var failure = Assert.IsType<DomainFailure>(staleUpdate.Value);
        var conflict = Assert.IsType<ConflictFailure>(failure.Value);
        Assert.Equal(ContentErrorCodes.CourseVersionConflict, conflict.Code);
    }

    [Fact]
    public async Task ChangeStatusAsync_PublishRequiresPublishedModuleAndLesson_ArchiveAndDraftInvalidateCache()
    {
        var repo = new InMemoryAdminContentRepository();
        var createAdminCourseCommand = new CreateAdminCourseCommandHandler(repo, new TargetLanguageValidator(new FakeLanguageRegistry([SpanishProfile])));
        var changeAdminCourseStatusCommand = new ChangeAdminCourseStatusCommandHandler(repo);

        var created = Assert.IsType<AdminCourseDetailDto>((await createAdminCourseCommand.HandleAsync(new CreateCourseRequest(
            "spanish-lifecycle",
            DefaultLocales.Spanish,
            DefaultLocales.Ukrainian,
            DefaultLocales.CefrScale,
            "A1",
            "Іспанська Lifecycle",
            "Опис"))).Value);

        // Cannot publish empty course
        var emptyPublish = await changeAdminCourseStatusCommand.HandleAsync(
            created.Id,
            new ChangeCourseStatusRequest(PublicationStatus.Published, created.Version));
        var emptyFailure = Assert.IsType<DomainFailure>(emptyPublish.Value);
        Assert.Equal(
            ContentErrorCodes.CourseCannotPublishWithoutVisibleLesson,
            Assert.IsType<ConflictFailure>(emptyFailure.Value).Code);

        // Add published module + published lesson
        var module = (CourseModule)CourseModule.Create(created.Id, "M1", "", 1).Value!;
        module.Update("M1", "", PublicationStatus.Published, module.Version);
        repo.Modules.Add(module);

        var lesson = (Lesson)Lesson.Create(module.Id, (Slug)Slug.Create("l1").Value!, "L1", "", "T", "E", 1).Value!;
        lesson.Update("L1", "", "T", "E", 1, PublicationStatus.Published, lesson.Version);
        repo.Lessons.Add(lesson);

        var published = Assert.IsType<AdminCourseDetailDto>((await changeAdminCourseStatusCommand.HandleAsync(
            created.Id,
            new ChangeCourseStatusRequest(PublicationStatus.Published, created.Version))).Value);
        Assert.Equal(PublicationStatus.Published, published.Status);
        Assert.Equal(2, published.Version);

        var archived = Assert.IsType<AdminCourseDetailDto>((await changeAdminCourseStatusCommand.HandleAsync(
            created.Id,
            new ChangeCourseStatusRequest(PublicationStatus.Archived, published.Version))).Value);
        Assert.Equal(PublicationStatus.Archived, archived.Status);
        Assert.Equal(3, archived.Version);

        var drafted = Assert.IsType<AdminCourseDetailDto>((await changeAdminCourseStatusCommand.HandleAsync(
            created.Id,
            new ChangeCourseStatusRequest(PublicationStatus.Draft, archived.Version))).Value);
        Assert.Equal(PublicationStatus.Draft, drafted.Status);
        Assert.Equal(4, drafted.Version);
        Assert.True(repo.CacheInvalidations >= 4);
    }

    private sealed class FakeLanguageRegistry(IReadOnlyList<LanguageProfileDto> active) : ILanguageRegistryReader
    {
        public Task<IReadOnlyList<LanguageProfileDto>> GetActiveLanguagesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(active);

        public Task<LanguageProfileDto?> FindActiveByCodeAsync(string code, CancellationToken cancellationToken = default) =>
            Task.FromResult(active.FirstOrDefault(l => string.Equals(l.Code, code, StringComparison.OrdinalIgnoreCase)));
    }

    internal sealed class InMemoryAdminContentRepository : IAdminContentRepository
    {
        public List<Course> Courses { get; } = [];
        public List<CourseModule> Modules { get; } = [];
        public List<Lesson> Lessons { get; } = [];
        public int CacheInvalidations { get; private set; }

        public Task<PagedCoursesResponse> SearchCoursesAsync(AdminCoursesQuery query, CancellationToken cancellationToken = default)
        {
            IEnumerable<Course> q = Courses;
            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                q = q.Where(c => c.Title.Contains(query.Search, StringComparison.OrdinalIgnoreCase) ||
                                 c.Slug.Contains(query.Search, StringComparison.OrdinalIgnoreCase));
            }

            if (!string.IsNullOrWhiteSpace(query.TargetLanguage))
            {
                q = q.Where(c => string.Equals(c.TargetLanguage.Value, query.TargetLanguage, StringComparison.OrdinalIgnoreCase));
            }

            if (!string.IsNullOrWhiteSpace(query.LevelCode))
            {
                q = q.Where(c => string.Equals(c.LevelCode, query.LevelCode, StringComparison.OrdinalIgnoreCase));
            }

            if (query.Status.HasValue)
            {
                q = q.Where(c => c.Status == query.Status.Value);
            }

            var list = q.ToList();
            var items = list.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
                .Select(c => new AdminCourseSummaryDto(
                    c.Id,
                    c.Slug,
                    c.TargetLanguage.Value,
                    c.InstructionLocale,
                    c.LevelScale,
                    c.LevelCode,
                    c.Title,
                    c.Summary,
                    c.CoverUrl,
                    c.Status,
                    c.Version,
                    c.Modules.Count,
                    c.Modules.Sum(m => m.Lessons.Count),
                    c.CreatedAtUtc))
                .ToArray();

            var totalPages = Math.Max(1, (int)Math.Ceiling(list.Count / (double)query.PageSize));
            return Task.FromResult(new PagedCoursesResponse(items, query.Page, query.PageSize, list.Count, totalPages));
        }

        public Task<Course?> FindCourseWithTreeAsync(Guid courseId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Courses.SingleOrDefault(c => c.Id == courseId));

        public Task<Course?> FindCourseByIdAsync(Guid courseId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Courses.SingleOrDefault(c => c.Id == courseId));

        public Task<bool> CourseSlugExistsAsync(string slug, CancellationToken cancellationToken = default) =>
            Task.FromResult(Courses.Any(c => string.Equals(c.Slug, slug, StringComparison.OrdinalIgnoreCase)));

        public Task<bool> HasPublishedVisibleLessonAsync(Guid courseId, CancellationToken cancellationToken = default)
        {
            var publishedModuleIds = Modules
                .Where(m => m.CourseId == courseId && m.Status == PublicationStatus.Published)
                .Select(m => m.Id)
                .ToHashSet();

            var hasVisible = Lessons.Any(l =>
                publishedModuleIds.Contains(l.ModuleId) &&
                l.Status == PublicationStatus.Published);

            return Task.FromResult(hasVisible);
        }

        public Task AddCourseAsync(Course course, CancellationToken cancellationToken = default)
        {
            Courses.Add(course);
            return Task.CompletedTask;
        }

        public Task<CourseModule?> FindModuleWithLessonsAsync(Guid moduleId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Modules.SingleOrDefault(m => m.Id == moduleId));

        public Task<IReadOnlyList<CourseModule>> GetCourseModulesOrderedAsync(Guid courseId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CourseModule>>(Modules.Where(m => m.CourseId == courseId).OrderBy(m => m.Position).ToList());

        public Task AddModuleAsync(CourseModule module, CancellationToken cancellationToken = default)
        {
            Modules.Add(module);
            return Task.CompletedTask;
        }

        public Task RemoveModuleAsync(CourseModule module, CancellationToken cancellationToken = default)
        {
            Modules.Remove(module);
            return Task.CompletedTask;
        }

        public Task ReorderModulesAsync(IReadOnlyList<CourseModule> orderedModules, CancellationToken cancellationToken = default)
        {
            for (var i = 0; i < orderedModules.Count; i++)
            {
                orderedModules[i].SetPosition(i + 1);
            }

            return Task.CompletedTask;
        }

        public Task<Lesson?> FindLessonByIdAsync(Guid lessonId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Lessons.SingleOrDefault(l => l.Id == lessonId));

        public Task<bool> LessonSlugExistsInModuleAsync(Guid moduleId, string slug, Guid? excludeLessonId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Lessons.Any(l =>
                l.ModuleId == moduleId &&
                string.Equals(l.Slug, slug, StringComparison.OrdinalIgnoreCase) &&
                (!excludeLessonId.HasValue || l.Id != excludeLessonId.Value)));

        public Task<int> GetNextLessonPositionAsync(Guid moduleId, CancellationToken cancellationToken = default)
        {
            var max = Lessons.Where(l => l.ModuleId == moduleId).Select(l => l.Position).DefaultIfEmpty(0).Max();
            return Task.FromResult(max + 1);
        }

        public Task AddLessonAsync(Lesson lesson, CancellationToken cancellationToken = default)
        {
            Lessons.Add(lesson);
            return Task.CompletedTask;
        }

        public Task RemoveLessonAsync(Lesson lesson, CancellationToken cancellationToken = default)
        {
            Lessons.Remove(lesson);
            return Task.CompletedTask;
        }

        public Task<AdminLessonPreviewDto?> FindLessonPreviewAsync(Guid lessonId, CancellationToken cancellationToken = default)
        {
            var lesson = Lessons.SingleOrDefault(l => l.Id == lessonId);
            if (lesson is null)
            {
                return Task.FromResult<AdminLessonPreviewDto?>(null);
            }

            var module = Modules.SingleOrDefault(m => m.Id == lesson.ModuleId);
            var course = module is null ? null : Courses.SingleOrDefault(c => c.Id == module.CourseId);
            if (module is null || course is null)
            {
                return Task.FromResult<AdminLessonPreviewDto?>(null);
            }

            return Task.FromResult<AdminLessonPreviewDto?>(new AdminLessonPreviewDto(
                lesson.Id,
                course.Id,
                course.Slug,
                course.Title,
                course.TargetLanguage.Value,
                module.Id,
                module.Title,
                lesson.Slug,
                lesson.Title,
                lesson.Summary,
                lesson.TheoryText,
                lesson.ExamplesText,
                lesson.Status,
                lesson.Version));
        }

        public Task MarkImportManuallyEditedAsync(Guid targetId, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task SaveChangesAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task InvalidateCatalogCacheAsync(CancellationToken cancellationToken = default)
        {
            CacheInvalidations++;
            return Task.CompletedTask;
        }
    }
}
