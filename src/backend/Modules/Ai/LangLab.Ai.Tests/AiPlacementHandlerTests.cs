using LangLab.Ai.Application.Gateway;
using LangLab.Ai.Application.Placement;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using Xunit;

namespace LangLab.Ai.Tests;

public sealed class AiPlacementHandlerTests
{
    [Fact]
    public void GetTest_ReturnsTenTieredLocalizedQuestions()
    {
        var handler = new AiPlacementHandler(new StubAgentRunner(_ =>
            throw new InvalidOperationException("Should not call AI for GetTest.")));

        var ukTest = handler.GetTest("es", "uk");
        var enTest = handler.GetTest("es", "en");

        Assert.Equal("es", ukTest.TargetLanguage);
        Assert.Equal("uk", ukTest.InstructionLocale);
        Assert.Equal(10, ukTest.Questions.Count);
        Assert.Contains(ukTest.Questions, q => q.LevelBand == "A1");
        Assert.Contains(ukTest.Questions, q => q.LevelBand == "C1");
        Assert.NotEqual(ukTest.Questions[0].Prompt, enTest.Questions[0].Prompt);
    }

    [Fact]
    public async Task EvaluateAsync_WithHighScoreAndAiSuccess_ReturnsAiRefinedLevelAndBreakdown()
    {
        var runner = new StubAgentRunner(_ =>
            new AgentRunResult<PlacementAgentOutput>(
                new PlacementAgentOutput(
                    "B2",
                    "Чудовий результат на рівні B2.",
                    ["Впевнені минулі часи", "Добрий subjuntivo"],
                    ["Ідіоми рівня C1"]),
                "gpt-4.1-nano",
                "AzureOpenAI",
                "placement-assessor-v1",
                "es-default",
                250,
                120,
                0.0001m,
                "trace-123",
                false));

        var handler = new AiPlacementHandler(runner);
        var defs = PlacementQuestionBank.GetDefinitions("es");
        // Answer first 8 correctly (A1..B2), miss C1
        var answers = defs.Select((q, idx) =>
            new PlacementAnswerSubmission(q.Id, idx < 8 ? q.CorrectIndex : (q.CorrectIndex + 1) % q.Options.Count)).ToArray();

        var outcome = await handler.EvaluateAsync(
            Guid.NewGuid(),
            new EvaluatePlacementRequest("es", "uk", answers, "Estudio español desde hace dos años."),
            "trace-123");

        var result = Assert.IsType<PlacementEvaluationResultDto>(outcome.Value);
        Assert.True(result.UsedAiEvaluation);
        Assert.Equal("B2", result.RecommendedLevel);
        Assert.Equal(8, result.CorrectCount);
        Assert.Equal(10, result.TotalQuestions);
        Assert.Equal(80, result.ScorePercent);
        Assert.Equal(5, result.Breakdown.Count);
        Assert.Equal("Чудовий результат на рівні B2.", result.Summary);
    }

    [Fact]
    public async Task EvaluateAsync_WhenAiUnavailable_FallsBackToDeterministicBaseline()
    {
        var runner = new StubAgentRunner(_ =>
            (DomainFailure)new UnexpectedFailure(AiErrorCodes.ProviderUnavailable, "Provider down"));

        var handler = new AiPlacementHandler(runner);
        var defs = PlacementQuestionBank.GetDefinitions("es");
        // Answer first 4 correctly (A1 + A2)
        var answers = defs.Select((q, idx) =>
            new PlacementAnswerSubmission(q.Id, idx < 4 ? q.CorrectIndex : (q.CorrectIndex + 1) % q.Options.Count)).ToArray();

        var outcome = await handler.EvaluateAsync(
            Guid.NewGuid(),
            new EvaluatePlacementRequest("es", "uk", answers),
            "trace-fallback");

        var result = Assert.IsType<PlacementEvaluationResultDto>(outcome.Value);
        Assert.False(result.UsedAiEvaluation);
        Assert.Equal("A2", result.RecommendedLevel);
        Assert.Equal(4, result.CorrectCount);
        Assert.Equal(40, result.ScorePercent);
        Assert.NotEmpty(result.Summary);
        Assert.NotEmpty(result.Strengths);
        Assert.NotEmpty(result.FocusAreas);
    }

    [Fact]
    public async Task EvaluateAsync_WithNoAnswers_ReturnsValidationFailure()
    {
        var handler = new AiPlacementHandler(new StubAgentRunner(_ =>
            throw new InvalidOperationException("Should not call AI.")));

        var outcome = await handler.EvaluateAsync(
            Guid.NewGuid(),
            new EvaluatePlacementRequest("es", "uk", []),
            "trace-empty");

        Assert.IsType<DomainFailure>(outcome.Value);
    }

    private sealed class StubAgentRunner(
        Func<AgentRunRequest, Outcome<AgentRunResult<PlacementAgentOutput>>> handler) : IAgentRunner
    {
        public Task<Outcome<AgentRunResult<TOutput>>> RunStructuredAsync<TOutput>(
            AgentRunRequest request,
            Func<TOutput, bool> schemaValidator,
            CancellationToken cancellationToken = default)
            where TOutput : notnull
        {
            var raw = handler(request);
            if (raw.Value is DomainFailure failure)
            {
                return Task.FromResult<Outcome<AgentRunResult<TOutput>>>(failure);
            }

            var typed = (AgentRunResult<PlacementAgentOutput>)raw.Value!;
            var converted = new AgentRunResult<TOutput>(
                (TOutput)(object)typed.Output,
                typed.Model,
                typed.Provider,
                typed.PromptVersion,
                typed.LanguageOverrideKey,
                typed.InputTokens,
                typed.OutputTokens,
                typed.CostUsd,
                typed.TraceId,
                typed.FromIdempotentCache);
            return Task.FromResult<Outcome<AgentRunResult<TOutput>>>(converted);
        }
    }
}
