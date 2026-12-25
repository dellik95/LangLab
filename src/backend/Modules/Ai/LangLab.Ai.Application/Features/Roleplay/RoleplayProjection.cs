using System.Text.Json;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Domain.Enums;

namespace LangLab.Ai.Application.Features.Roleplay;

internal static class RoleplayProjection
{
    internal static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    internal sealed record StoredRoleplayMessageMeta(
        string? Explanation,
        IReadOnlyList<TutorCorrectionDto>? Corrections,
        IReadOnlyList<string>? Tips,
        IReadOnlyList<string>? FollowUpPrompts);

    internal static RoleplaySessionSummaryDto MapSummary(RoleplaySession session)
    {
        var scenario = RoleplayScenarioCatalog.FindById(session.ScenarioId);
        var isEn = session.InstructionLocale == "en";
        var completed = ParseStringSet(session.CompletedMissionsJson);
        var title = scenario is not null
            ? (isEn ? scenario.TitleEn : scenario.TitleUk)
            : session.ScenarioId;

        return new RoleplaySessionSummaryDto(
            session.Id,
            session.ScenarioId,
            session.ScenarioVersion,
            title,
            session.ConversationId,
            session.TargetLanguage,
            session.InstructionLocale,
            session.LevelCode,
            session.Status.ToString(),
            completed.Count,
            scenario?.Missions.Count ?? 3,
            session.CreatedAtUtc,
            session.UpdatedAtUtc,
            session.FinishedAtUtc);
    }

    internal static RoleplaySessionDetailDto MapDetail(
        RoleplaySession session,
        RoleplayScenarioDefinition scenario,
        IReadOnlyList<AiMessage> messages)
    {
        var isEn = session.InstructionLocale == "en";
        var completed = ParseStringSet(session.CompletedMissionsJson);
        var scenarioDto = RoleplayScenarioCatalog.ToDto(scenario, isEn, completed);

        RoleplaySummaryDto? summary = null;
        if (!string.IsNullOrWhiteSpace(session.SummaryJson))
        {
            try
            {
                summary = JsonSerializer.Deserialize<RoleplaySummaryDto>(session.SummaryJson, JsonOptions);
            }
            catch
            {
                summary = null;
            }
        }

        return new RoleplaySessionDetailDto(
            session.Id,
            scenarioDto,
            session.ConversationId,
            session.Status.ToString(),
            scenarioDto.Missions,
            messages.Select(MapMessage).ToArray(),
            summary,
            session.CreatedAtUtc,
            session.UpdatedAtUtc,
            session.FinishedAtUtc);
    }

    internal static AiMessageDto MapMessage(AiMessage msg)
    {
        StoredRoleplayMessageMeta? meta = null;
        if (msg.Role == AiMessageRole.Assistant && !string.IsNullOrWhiteSpace(msg.MetadataJson))
        {
            try
            {
                meta = JsonSerializer.Deserialize<StoredRoleplayMessageMeta>(msg.MetadataJson, JsonOptions);
            }
            catch
            {
                meta = null;
            }
        }

        return new AiMessageDto(
            msg.Id,
            msg.ConversationId,
            msg.Role.ToString(),
            msg.Sequence,
            msg.Content,
            msg.State.ToString(),
            msg.ClientMessageId,
            meta?.Explanation,
            meta?.Corrections ?? [],
            meta?.Tips ?? [],
            [],
            meta?.FollowUpPrompts ?? [],
            msg.PromptVersion,
            msg.Model,
            msg.TraceId,
            msg.ErrorCode,
            msg.CreatedAtUtc);
    }

    internal static HashSet<string> ParseStringSet(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        try
        {
            var items = JsonSerializer.Deserialize<string[]>(json, JsonOptions) ?? [];
            return items.Where(x => !string.IsNullOrWhiteSpace(x)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        }
        catch
        {
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }
    }

    internal static string NormalizeLocale(string? locale) =>
        string.Equals(locale?.Trim(), "en", StringComparison.OrdinalIgnoreCase) ? "en" : "uk";
}
