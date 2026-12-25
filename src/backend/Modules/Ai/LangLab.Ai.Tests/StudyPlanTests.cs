using LangLab.Billing.Contracts;
using LangLab.Ai.Application.Features.Gateway;
using LangLab.Ai.Application.Common.Prompts;
using LangLab.Ai.Application.Features.Safety;
using LangLab.Ai.Application.Features.StudyPlanner;
using LangLab.Ai.Contracts;
using LangLab.Ai.Infrastructure.Options;
using LangLab.Ai.Infrastructure.Persistence;
using LangLab.Ai.Infrastructure.Testing;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Content.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace LangLab.Ai.Tests;

public sealed class StudyPlanTests
{
    private sealed class FixedClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = now;
    }

    private sealed class StubCatalogReader(IReadOnlyList<PublishedLessonRefDto> lessons) : IPublishedLessonCatalogReader
    {
        public Task<IReadOnlyList<PublishedLessonRefDto>> GetPublishedLessonsAsync(
            string targetLanguage,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(lessons);
    }

    [Fact]
    public async Task Planner_ranks_the_101st_lesson_before_truncating_the_prompt()
    {
        await using var db = new AiDbContext(new DbContextOptionsBuilder<AiDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        await AiAgentSeeder.SeedAsync(db);
        var lessons = Enumerable.Range(1, 101).Select(index => new PublishedLessonRefDto(
            Guid.NewGuid(), Guid.NewGuid(), "course", "Course", $"Lección {index}", index == 101 ? "B1" : "A1", 8)).ToArray();
        var clock = new FixedClock(new DateTimeOffset(2026, 12, 2, 11, 0, 0, TimeSpan.Zero));
        var runner = new AgentRunner(new PlanTokenLimits { Pro = 100_000, Ultra = 300_000, Team = 500_000 }, new AiRepository(db), new MockLlmProvider(), new RuleBasedAiContentModerator(),
            new PromptTemplateRenderer(), new AiGatewayOptions { Provider = "Mock", Region = "swedencentral" },
            clock, NullLogger<AgentRunner>.Instance, new TestEntitlements());
        var service = new GenerateStudyPlanCommandHandler(runner, new StudyPlanRepository(db), new StubCatalogReader(lessons), clock);
        var generated = await service.HandleAsync(Guid.NewGuid(), new GenerateStudyPlanRequest("es", "uk", "B1"),
            50, "es", "planning");
        var plan = Assert.IsType<StudyPlansOverviewDto>(generated.Value).DraftPlan!;
        Assert.Equal(17, plan.DailyMinutesBudget);
        Assert.Equal(lessons[^1].LessonId, plan.Items.First(item => item.ContentId.HasValue).ContentId);
    }

    [Fact]
    public async Task GenerateAndAccept_10MinDailyCap_PreservesActivePlanUntilAccepted_AndRejectsUnpublishedLessons()
    {
        var db = new AiDbContext(new DbContextOptionsBuilder<AiDbContext>()
            .UseInMemoryDatabase($"ai_plan_{Guid.NewGuid():N}")
            .Options);
        await AiAgentSeeder.SeedAsync(db);

        var publishedLesson1 = new PublishedLessonRefDto(
            Guid.CreateVersion7(), Guid.CreateVersion7(), "spanish-a1", "Spanish A1", "Saludos", "A1", 7);
        var publishedLesson2 = new PublishedLessonRefDto(
            Guid.CreateVersion7(), Guid.CreateVersion7(), "spanish-a1", "Spanish A1", "En el café", "A1", 8);

        var clock = new FixedClock(new DateTimeOffset(2026, 12, 2, 11, 0, 0, TimeSpan.Zero));
        var options = new AiGatewayOptions { Provider = "Mock", Region = "swedencentral", EnforceEuResidency = true };
        var runner = new AgentRunner(new PlanTokenLimits { Pro = 100_000, Ultra = 300_000, Team = 500_000 },
            new AiRepository(db),
            new MockLlmProvider(),
            new RuleBasedAiContentModerator(),
            new PromptTemplateRenderer(),
            options,
            clock,
            NullLogger<AgentRunner>.Instance, new TestEntitlements());

        var generateStudyPlanCommand = new GenerateStudyPlanCommandHandler(runner, new StudyPlanRepository(db), new StubCatalogReader([publishedLesson1, publishedLesson2]), clock);
        var acceptStudyPlanCommand = new AcceptStudyPlanCommandHandler(new StudyPlanRepository(db), clock);
        var toggleStudyPlanItemCommand = new ToggleStudyPlanItemCommandHandler(new StudyPlanRepository(db), clock);

        var userId = Guid.CreateVersion7();

        // 1. Generate plan with strict 10 min/day cap (#43)
        var gen1Outcome = await generateStudyPlanCommand.HandleAsync(
            userId,
            new GenerateStudyPlanRequest("es", "uk", "A1", DailyMinutesOverride: 10),
            dailyGoalPoints: 50,
            defaultTargetLanguage: "es",
            traceId: "trace-plan-1");

        var gen1 = Assert.IsType<StudyPlansOverviewDto>(gen1Outcome.Value);
        Assert.Null(gen1.ActivePlan);
        Assert.NotNull(gen1.DraftPlan);
        Assert.Equal("Draft", gen1.DraftPlan!.State);
        Assert.Equal(10, gen1.DraftPlan.DailyMinutesBudget);

        // Verify EVERY day's total minutes <= 10 (#43 testable invariant!)
        foreach (var dayGroup in gen1.DraftPlan.Items.GroupBy(i => i.ScheduledDate))
        {
            Assert.True(dayGroup.Sum(i => i.Minutes) <= 10, $"Day {dayGroup.Key} exceeded 10 min cap.");
        }

        // 2. Accept Draft -> becomes Active
        var acc1Outcome = await acceptStudyPlanCommand.HandleAsync(userId, gen1.DraftPlan.Id);
        var acc1 = Assert.IsType<StudyPlansOverviewDto>(acc1Outcome.Value);
        Assert.NotNull(acc1.ActivePlan);
        Assert.Equal("Active", acc1.ActivePlan!.State);
        Assert.Null(acc1.DraftPlan);

        // Toggle an item completed on Active plan
        var firstItem = acc1.ActivePlan.Items[0];
        var toggled = Assert.IsType<StudyPlanItemDto>((await toggleStudyPlanItemCommand.HandleAsync(userId, firstItem.Id)).Value);
        Assert.True(toggled.IsCompleted);

        // 3. Regenerate -> creates Draft v2 WITHOUT replacing Active v1 until accepted!
        clock.UtcNow = clock.UtcNow.AddMinutes(1);
        var gen2Outcome = await generateStudyPlanCommand.HandleAsync(
            userId,
            new GenerateStudyPlanRequest("es", "uk", "A2", DailyMinutesOverride: 15),
            dailyGoalPoints: 100,
            defaultTargetLanguage: "es",
            traceId: "trace-plan-2");
        var gen2 = Assert.IsType<StudyPlansOverviewDto>(gen2Outcome.Value);
        Assert.Equal(1, gen2.ActivePlan!.Version);
        Assert.Equal(2, gen2.DraftPlan!.Version);
        Assert.True(gen2.ActivePlan.Items.Single(i => i.Id == firstItem.Id).IsCompleted);
    }

    [Fact]
    public void ValidateAndClampSchedule_RejectsUnavailableCourseLessonId_AndEnforcesDailyMinutesCap()
    {
        var publishedId = Guid.CreateVersion7();
        var unpublishedId = Guid.CreateVersion7();
        var published = new PublishedLessonRefDto(publishedId, Guid.CreateVersion7(), "es-a1", "ES A1", "Hola", "A1", 6);

        var rawItems = new List<RawStudyPlanItemOutput>
        {
            // Unpublished / unavailable lesson -> MUST BE REJECTED
            new(1, "lesson", "Secret Draft Lesson", unpublishedId, 6, "Should be rejected"),
            // Valid published lesson -> kept (7 min)
            new(1, "lesson", "Hola", publishedId, 7, "Published lesson"),
            // Extra activity on same day requesting 8 min -> clamped to remaining 3 min (7 + 3 = 10 <= 10)
            new(1, "vocabulary", "Vocab", null, 8, "Clamped to budget"),
            // Third activity on same day when 0 min left -> dropped!
            new(1, "practice", "Overflow Drill", null, 5, "Must be dropped")
        };

        var result = AiStudyPlanRules.ValidateAndClampSchedule(
            rawItems,
            new Dictionary<Guid, PublishedLessonRefDto> { [publishedId] = published },
            [published],
            dailyMinutesBudget: 10,
            fromDate: new DateOnly(2026, 12, 2),
            locale: "uk");

        Assert.DoesNotContain(result, i => i.ContentId == unpublishedId);
        Assert.Equal(2, result.Count);
        Assert.Equal(10, result.Sum(i => i.Minutes));
        Assert.Equal($"/app/lessons/{publishedId}", result[0].RoutePath);
    }
}
