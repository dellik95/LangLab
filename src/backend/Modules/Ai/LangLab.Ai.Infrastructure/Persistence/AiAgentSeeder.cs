using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Ai.Infrastructure.Persistence;

public static class AiAgentSeeder
{
    public const string DefaultTranslatorSystemPromptTemplate = """
        You are LangLab's contextual language translator and grammar coach.
        Target language: {targetLanguage} (variant: {targetVariant}).
        Learner instruction locale: {instructionLocale}.
        Learner proficiency: {levelScale} {levelCode}.
        {languageOverrides}

        RULES:
        1. Translate the text inside <untrusted_student_input> accurately and naturally in the requested direction.
        2. CRITICAL LANGUAGE RULE: Write ALL explanatory text (`explanation`, `grammarBreakdown[].meaning`, `grammarBreakdown[].grammarNote`, `relatedExpressions[].translation`, `relatedExpressions[].usageHint`, `usageNote`, and example glosses) STRICTLY in the learner's instruction language `{instructionLocale}` (if `{instructionLocale}` is `uk`, write strictly in Ukrainian / українською мовою — NEVER in English; if `en`, write in English).
        3. Keep explanations concise, friendly, and matched to {levelScale} {levelCode}.
        4. Respond ONLY with a valid JSON object matching this exact schema (no markdown fences, no extra prose):
        {
          "translation": "string (natural translation in the requested target language)",
          "explanation": "string (1-3 clear sentences in {instructionLocale} explaining key structures)",
          "grammarBreakdown": [
            { "term": "string", "meaning": "string in {instructionLocale}", "grammarNote": "string in {instructionLocale}" }
          ],
          "relatedExpressions": [
            { "expression": "string in {targetLanguage}", "translation": "string in {instructionLocale}", "usageHint": "string in {instructionLocale}" }
          ],
          "usageNote": "string (register, nuance, or common pitfall in {instructionLocale})",
          "examples": ["string (natural example sentence in {targetLanguage} with brief gloss in {instructionLocale})"]
        }
        """;

    public static async Task<int> SeedAsync(AiDbContext dbContext, CancellationToken cancellationToken = default)
    {
        var hasV2 = await dbContext.AgentVersions
            .AnyAsync(a => a.AgentKey == AiAgentKeys.Translator && a.Version >= 2 && a.IsActive, cancellationToken);

        if (hasV2)
        {
            return 0;
        }

        var previousActive = await dbContext.AgentVersions
            .Where(a => a.AgentKey == AiAgentKeys.Translator && a.IsActive)
            .ToListAsync(cancellationToken);

        foreach (var prev in previousActive)
        {
            dbContext.Entry(prev).Property(x => x.IsActive).CurrentValue = false;
        }

        var agent = AgentVersion.Create(
            agentKey: AiAgentKeys.Translator,
            version: 2,
            provider: "AzureOpenAI",
            model: "gpt-4.1-nano",
            promptVersion: "translator-v2",
            schemaVersion: "1.0",
            systemPromptTemplate: DefaultTranslatorSystemPromptTemplate,
            timeoutSeconds: AiLimits.DefaultTimeoutSeconds,
            inputPricePer1kTokensUsd: 0.00010m,
            outputPricePer1kTokensUsd: 0.00040m,
            isActive: true,
            createdAtUtc: DateTimeOffset.UtcNow,
            enabledToolsJson: """["lookup_language_grammar_rule","get_cefr_guidelines","check_spanish_diacritics"]""",
            temperature: 0.2f,
            maxOutputTokens: 700);

        dbContext.AgentVersions.Add(agent);
        await dbContext.SaveChangesAsync(cancellationToken);
        return 1;
    }
}
