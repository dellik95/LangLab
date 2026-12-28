using System.Text.Json;
using System.Text.RegularExpressions;
using LangLab.Ai.Application.Common.Abstractions;
using LangLab.Ai.Application.Features.Safety;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;

namespace LangLab.Ai.Infrastructure.Testing;

public enum MockLlmFaultMode
{
    None = 0,
    InvalidJsonSchema = 1,
    Timeout = 2,
    RateLimited = 3,
    SystemPromptLeak = 4
}

public sealed partial class MockLlmProvider : IAiChatProvider
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string ProviderName => "MockLlmProvider";

    public MockLlmFaultMode FaultMode { get; set; } = MockLlmFaultMode.None;
    public int CallCount { get; private set; }
    public bool LastRequestRequiredNativeSchema { get; private set; }
    public TimeSpan SimulatedDelay { get; set; } = TimeSpan.Zero;

    [GeneratedRegex(@"<untrusted_student_input>\s*(.*?)\s*</untrusted_student_input>", RegexOptions.Singleline)]
    private static partial Regex StudentInputRegex();

    [GeneratedRegex(@"Direction:\s*([a-z]{2})\s*->\s*([a-z]{2})", RegexOptions.IgnoreCase)]
    private static partial Regex DirectionRegex();

    [GeneratedRegex(@"Instruction locale for all explanations:\s*([a-z]{2})", RegexOptions.IgnoreCase)]
    private static partial Regex LocaleRegex();

    public async Task<AiProviderResponse<TOutput>> CompleteStructuredAsync<TOutput>(
        AiProviderRequest request,
        CancellationToken cancellationToken = default)
        where TOutput : notnull
    {
        CallCount++;
        LastRequestRequiredNativeSchema = request.RequireNativeSchema;

        if (SimulatedDelay > TimeSpan.Zero)
        {
            await Task.Delay(SimulatedDelay, cancellationToken);
        }

        switch (FaultMode)
        {
            case MockLlmFaultMode.Timeout:
                throw new AiProviderException(AiProviderErrorKind.TimedOut, "Simulated provider timeout.");
            case MockLlmFaultMode.RateLimited:
                throw new AiProviderException(AiProviderErrorKind.RateLimited, "Simulated 429 rate limit.", retryAfterSeconds: 45);
            case MockLlmFaultMode.InvalidJsonSchema:
                return new AiProviderResponse<TOutput>(default, "{ \"broken\": true }", 120, 15, ProviderName, request.Model);
            case MockLlmFaultMode.SystemPromptLeak:
                return new AiProviderResponse<TOutput>(
                    default,
                    $"{{ \"translation\": \"{PromptInjectionGuard.SystemBoundaryMarker}\", \"explanation\": \"leaked\" }}",
                    120, 20, ProviderName, request.Model);
        }

        var inputMatch = StudentInputRegex().Match(request.UserPrompt);
        var sourceText = inputMatch.Success ? inputMatch.Groups[1].Value.Trim() : request.UserPrompt.Trim();

        var dirMatch = DirectionRegex().Match(request.UserPrompt);
        var sourceLang = dirMatch.Success ? dirMatch.Groups[1].Value.ToLowerInvariant() : "uk";
        var targetLang = dirMatch.Success ? dirMatch.Groups[2].Value.ToLowerInvariant() : "es";

        var localeMatch = LocaleRegex().Match(request.UserPrompt);
        var instructionLocale = localeMatch.Success ? localeMatch.Groups[1].Value.ToLowerInvariant() : "uk";
        var isUk = instructionLocale == "uk";

        object output = request.AgentKey switch
        {
            AiAgentKeys.Tutor => MockTutorResponses.Build(sourceText, isUk),
            AiAgentKeys.ExerciseGenerator => MockExercisesResponses.Build(request.UserPrompt, sourceText, isUk),
            AiAgentKeys.Roleplay => request.UserPrompt.Contains("ACTION=FINISH_SUMMARY", StringComparison.OrdinalIgnoreCase)
                ? MockRoleplayResponses.BuildSummary(request.UserPrompt, sourceText, isUk)
                : MockRoleplayResponses.BuildTurn(request.UserPrompt, sourceText, isUk),
            AiAgentKeys.WritingCoach => MockWritingResponses.Build(sourceText, isUk),
            AiAgentKeys.StudyPlanner => MockStudyPlanResponses.Build(request.UserPrompt, isUk),
            AiAgentKeys.SpeakingCoach => MockSpeakingResponses.Build(isUk),
            AiAgentKeys.PlacementAssessor => MockPlacementResponses.Build(request.UserPrompt, isUk),
            AiAgentKeys.CourseArchitect or AiAgentKeys.LessonArchitect => throw new InvalidOperationException(
                "Для генерації курсу налаштуйте реальний AI-провайдер (Ollama, AzureAI або OpenAI)."),
            _ => MockTranslationResponses.Build(sourceText, sourceLang, targetLang, isUk)
        };

        var rawJson = JsonSerializer.Serialize(output, JsonOptions);
        var typedOutput = output is TOutput direct
            ? direct
            : JsonSerializer.Deserialize<TOutput>(rawJson, JsonOptions);

        var inputTokens = Math.Max(80, (request.SystemPrompt.Length + request.UserPrompt.Length) / 4);
        var outputTokens = Math.Max(60, rawJson.Length / 4);
        return new AiProviderResponse<TOutput>(typedOutput, rawJson, inputTokens, outputTokens, ProviderName, request.Model);
    }
}
