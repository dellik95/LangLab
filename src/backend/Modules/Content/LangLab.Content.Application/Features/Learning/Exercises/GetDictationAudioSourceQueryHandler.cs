using System.Text.Json;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;

namespace LangLab.Content.Application.Features.Learning.Exercises;

public sealed class GetDictationAudioSourceQueryHandler(IExerciseRepository repository)
{
    public async Task<Outcome<DictationTranscriptDto>> HandleAsync(
        Guid userId,
        Guid sessionId,
        Guid itemId,
        CancellationToken cancellationToken = default)
    {
        var session = await repository.FindSessionByIdWithDetailsAsync(sessionId, cancellationToken);
        if (session is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.SessionNotFound, "Practice session not found.");
        }

        if (session.UserId != userId)
        {
            return (DomainFailure)new ForbiddenFailure(ContentErrorCodes.SessionForbidden, "You do not have access to this practice session.");
        }

        var item = session.Items.SingleOrDefault(i => i.Id == itemId);
        if (item is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.ExerciseNotFound, "Session item not found.");
        }

        var audioText = ExtractDictationText(item.AnswerKeySnapshotJson);
        if (string.IsNullOrWhiteSpace(audioText))
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.AudioAssetNotFound, "No audio text available for this exercise item.");
        }

        return new DictationTranscriptDto(item.Id, audioText, session.TargetLanguage.Value);
    }

    private static string? ExtractDictationText(string answerKeyJson)
    {
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(answerKeyJson) ? "{}" : answerKeyJson);
            var root = doc.RootElement;
            if (root.TryGetProperty("audioText", out var at) && at.ValueKind == JsonValueKind.String)
            {
                var val = at.GetString()?.Trim();
                if (!string.IsNullOrWhiteSpace(val)) return val;
            }

            if (root.TryGetProperty("acceptedAnswers", out var arr) && arr.ValueKind == JsonValueKind.Array)
            {
                foreach (var el in arr.EnumerateArray())
                {
                    if (el.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(el.GetString()))
                    {
                        return el.GetString()!.Trim();
                    }
                }
            }
        }
        catch (JsonException) { }

        return null;
    }
}
