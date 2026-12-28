using System.Text.Json;
using LangLab.Ai.Domain.Entities;

namespace LangLab.Ai.Application.Features.Admin;

internal static class AgentVersionMapping
{
    internal static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    internal static AdminAgentVersionDto MapVersion(AgentVersion v) => new(
        v.Id,
        v.AgentKey,
        v.Version,
        v.Provider,
        v.Model,
        v.PromptVersion,
        v.SchemaVersion,
        v.SystemPromptTemplate,
        v.EnabledToolsJson,
        v.LanguageOverridesJson,
        v.Temperature,
        v.MaxOutputTokens,
        v.TimeoutSeconds,
        v.InputPricePer1kTokensUsd,
        v.OutputPricePer1kTokensUsd,
        v.IsActive,
        v.IsEnabled,
        v.Status.ToString(),
        v.Notes,
        v.PublishedAtUtc,
        v.PublishedBy,
        v.EvalStatus.ToString(),
        v.EvalPassRate,
        v.EvalPassedAtUtc,
        v.EvalSummaryJson,
        v.CreatedAtUtc);

    internal static AdminAgentEvalRunDto MapEvalRun(AgentEvalRun r)
    {
        AdminAgentEvalCaseDto[] cases;
        try
        {
            cases = JsonSerializer.Deserialize<AdminAgentEvalCaseDto[]>(r.DetailsJson, JsonOptions) ?? [];
        }
        catch (JsonException)
        {
            cases = [];
        }

        return new AdminAgentEvalRunDto(
            r.Id,
            r.AgentVersionId,
            r.AgentKey,
            r.TargetLanguage,
            r.TotalCases,
            r.PassedCases,
            r.PassRate,
            r.Threshold,
            r.Passed,
            cases,
            r.ExecutedBy,
            r.ExecutedAtUtc);
    }
}
