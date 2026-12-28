using System.Text.Json;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using static LangLab.Ai.Application.Features.ExerciseGenerator.ExerciseGeneratorRules;

namespace LangLab.Ai.Application.Features.ExerciseGenerator;

public static class ExerciseSetCompletion
{
    public static bool Restore(GenerationJob job, UsageReservation reservation, AiExecutionLog? log, DateTimeOffset now)
    {
        ExerciseGeneratorAgentOutput? output = null;
        try
        {
            if (reservation.ResultJson is { } json)
                output = JsonSerializer.Deserialize<ExerciseGeneratorAgentOutput>(json, JsonOptions);
        }
        catch (JsonException) { /* An unreadable paid response must never trigger a new provider call. */ }

        return TryComplete(job, output, log?.PromptVersion, log?.Model, reservation.TraceId, now);
    }

    internal static bool TryComplete(GenerationJob job, ExerciseGeneratorAgentOutput? output,
        string? promptVersion, string? model, string traceId, DateTimeOffset now)
    {
        if (output is not null && ValidateGeneratedSet(output, job.RequestedCount, job.ExerciseType))
        {
            var attribution = promptVersion is null ? $"ai:{AiAgentKeys.ExerciseGenerator}"
                : $"ai:{AiAgentKeys.ExerciseGenerator}:{promptVersion}";
            var exercises = new List<GeneratedExercise>(job.RequestedCount);
            foreach (var item in output.Exercises)
            {
                if (!TryNormalizeExercise(job.Id, exercises.Count + 1, job.Topic, item, attribution, out var exercise))
                    break;
                exercises.Add(exercise);
            }
            if (exercises.Count == job.RequestedCount)
            {
                foreach (var exercise in exercises) job.AddExercise(exercise);
                job.MarkCompleted(promptVersion, model, traceId, now);
                return true;
            }
        }
        job.MarkValidationFailed(AiErrorCodes.SchemaValidationFailed, promptVersion, model, traceId, now);
        return false;
    }
}
