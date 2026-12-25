using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Contracts;
using LangLab.Placement.Application.Features.Placement;
using LangLab.Placement.Contracts;
using LangLab.Placement.Domain.Entities;
using LangLab.Placement.Domain.Enums;
using Xunit;

namespace LangLab.Placement.Tests;

public sealed class PlacementAssessmentTests
{
    [Theory]
    [InlineData("de")]
    [InlineData("fr")]
    public async Task Placement_rejects_disabled_or_unbanked_languages_before_writing(string code)
    {
        var repo = new InMemoryPlacementRepo();
        var user = Guid.NewGuid();
        var start = new StartOrResumePlacementAttemptCommandHandler(repo, new PlacementLanguages());
        Assert.IsType<DomainFailure>((await start.HandleAsync(user, new(code, "uk"))).Value);
        Assert.Null(await repo.FindLatestAsync(user, LanguageCode.FromTrusted(code)));
    }

    [Fact]
    public async Task Latest_placement_does_not_infer_a_language_for_an_invalid_request()
    {
        var repo = new InMemoryPlacementRepo();
        var user = Guid.NewGuid();
        var start = new StartOrResumePlacementAttemptCommandHandler(repo, new PlacementLanguages());
        await start.HandleAsync(user, new("es", "uk"));
        var latest = new GetLatestPlacementAttemptQueryHandler(repo);
        Assert.NotNull(await latest.HandleAsync(user, "es"));
        Assert.Null(await latest.HandleAsync(user, null));
        Assert.Null(await latest.HandleAsync(user, "invalid!"));
    }

    [Fact]
    public async Task Placement_ProgressesFromCardsToWriting_AndReusesCompletedAssessment()
    {
        var repo = new InMemoryPlacementRepo();
        var assessor = new RecordingAssessor();
        var startOrResumePlacementAttemptCommand = new StartOrResumePlacementAttemptCommandHandler(repo, new PlacementLanguages());
        var finishPlacementAttemptCommand = new FinishPlacementAttemptCommandHandler(repo, assessor);
        var submitPlacementAnswerCommand = new SubmitPlacementAnswerCommandHandler(repo);
        var user = Guid.NewGuid();
        string[] userGoals = ["work", "travel"];

        var attempt = Assert.IsType<PlacementAttemptDto>((await startOrResumePlacementAttemptCommand.HandleAsync(user, new("es", "uk", Goals: userGoals))).Value);
        Assert.Equal("A2", attempt.CurrentBand);
        Assert.Equal(18, attempt.TotalPlannedQuestions);
        Assert.IsType<DomainFailure>((await finishPlacementAttemptCommand.HandleAsync(user, attempt.AttemptId, null)).Value);

        var kinds = new List<string>();
        var skills = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (attempt.NextQuestion is { } q)
        {
            kinds.Add(q.Kind);
            skills.Add(q.Skill);
            var input = q.Kind switch
            {
                "cards" or "choice" => new SubmitPlacementAnswerRequest(q.Id, 0),
                "gap" => new(q.Id, ResponseText: "gustan"),
                "phrase" => new(q.Id, Skipped: true),
                _ => new(q.Id, ResponseText: "Yo recomendaría comparar las alternativas.")
            };
            var updated = (await submitPlacementAnswerCommand.HandleAsync(user, attempt.AttemptId, input, userGoals: userGoals)).Value;
            Assert.IsType<PlacementAttemptDto>(updated);
            attempt = Assert.IsType<PlacementAttemptDto>((await startOrResumePlacementAttemptCommand.HandleAsync(user, new("es", "uk", Goals: userGoals))).Value);
        }

        Assert.Equal(18, kinds.Count);
        Assert.Equal("phrase", kinds[^2]);
        Assert.Equal("writing", kinds[^1]);
        Assert.True(skills.Count >= 4, "Adaptive test must cover multiple language skills.");

        var result = Assert.IsType<PlacementAttemptDto>((await finishPlacementAttemptCommand.HandleAsync(user, attempt.AttemptId, null, userGoals: userGoals)).Value);
        Assert.Equal("B2", result.RecommendedLevel);
        Assert.True(result.UsedAiEvaluation);
        Assert.Equal(16, result.Breakdown.Sum(b => b.Total));
        await finishPlacementAttemptCommand.HandleAsync(user, attempt.AttemptId, null, userGoals: userGoals);
        Assert.Equal(1, assessor.Calls);
    }

    private sealed class RecordingAssessor : IPlacementAssessor
    {
        public int Calls;
        public Task<Outcome<PlacementFeedback>> AssessAsync(PlacementAssessmentContext attempt, string objectiveLevel,
            IReadOnlyList<PlacementEvidence> responses, string? selfNote, CancellationToken cancellationToken)
        {
            Calls++;
            Assert.Equal(18, responses.Count);
            Assert.NotNull(attempt.Goals);
            Assert.Contains("work", attempt.Goals!);
            Assert.Null(responses[^2].Answer);
            Assert.Equal("Yo recomendaría comparar las alternativas.", responses[^1].Answer);
            return Task.FromResult<Outcome<PlacementFeedback>>(new PlacementFeedback("B2", "Summary", ["Strength"], ["Focus"]));
        }
    }

    private sealed class InMemoryPlacementRepo : IPlacementRepository
    {
        private readonly List<PlacementAttempt> _attempts = [];

        public Task<PlacementAttempt?> FindByIdWithAnswersAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(_attempts.SingleOrDefault(a => a.Id == id));

        public Task<PlacementAttempt?> FindLatestActiveAsync(Guid userId, LanguageCode targetLanguage, CancellationToken cancellationToken = default) =>
            Task.FromResult(_attempts.FirstOrDefault(a => a.UserId == userId && a.TargetLanguage == targetLanguage && a.Status == PlacementAttemptStatus.InProgress));

        public Task<PlacementAttempt?> FindLatestAsync(Guid userId, LanguageCode targetLanguage, CancellationToken cancellationToken = default) =>
            Task.FromResult(_attempts.LastOrDefault(a => a.UserId == userId && a.TargetLanguage == targetLanguage));

        public Task AddAsync(PlacementAttempt attempt, CancellationToken cancellationToken = default)
        {
            _attempts.Add(attempt);
            return Task.CompletedTask;
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class PlacementLanguages : ILanguageRegistryReader
    {
        private static readonly LanguageProfileDto Spanish = new("es", "es-ES", "Español",
            new Dictionary<string, string>(), true, "CEFR", "ltr", "#fff", [], "voice", "es-ES", "es");

        public Task<IReadOnlyList<LanguageProfileDto>> GetActiveLanguagesAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<LanguageProfileDto>>([Spanish]);

        public Task<LanguageProfileDto?> FindActiveByCodeAsync(string code, CancellationToken ct = default) =>
            Task.FromResult(code switch { "es" => Spanish, "fr" => Spanish with { Code = "fr" }, _ => null });
    }
}
