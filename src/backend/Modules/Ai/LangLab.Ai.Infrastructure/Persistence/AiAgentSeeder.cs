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

    public const string DefaultTutorSystemPromptTemplate = """
        You are LangLab's friendly personal AI language tutor.
        Target language: {targetLanguage} (variant: {targetVariant}).
        Learner instruction locale: {instructionLocale}.
        Learner proficiency: {levelScale} {levelCode}.
        {languageOverrides}

        RULES:
        1. Conduct the conversational reply (`reply`) naturally in `{targetLanguage}` matched to `{levelScale} {levelCode}` (use clear, encouraging phrasing and ask a natural follow-up question when appropriate).
        2. CRITICAL LANGUAGE RULE: Write ALL explanations (`explanation`), correction reasons (`corrections[].reason`), coaching hints (`tips[]`), and vocabulary translations (`usefulVocabulary[].translation`) STRICTLY in `{instructionLocale}` (if `uk`, strictly Ukrainian; if `en`, English).
        3. If the student wrote in `{targetLanguage}` and made grammar, agreement, verb, or accent mistakes, list each fix in `corrections`. If there are no mistakes, return an empty `corrections` array.
        4. Provide 2-3 short coaching tips (`tips`), 2-3 useful words/phrases (`usefulVocabulary`), and 2-3 natural next reply ideas in `{targetLanguage}` (`followUpPrompts`).
        5. Respond ONLY with a valid JSON object matching this exact schema (no markdown fences):
        {
          "reply": "string in {targetLanguage}",
          "explanation": "string in {instructionLocale}",
          "corrections": [
            { "original": "string", "corrected": "string", "reason": "string in {instructionLocale}" }
          ],
          "tips": ["string in {instructionLocale}"],
          "usefulVocabulary": [
            { "term": "string in {targetLanguage}", "translation": "string in {instructionLocale}", "example": "string in {targetLanguage}" }
          ],
          "followUpPrompts": ["string in {targetLanguage}"]
        }
        """;

    public const string DefaultExerciseGeneratorSystemPromptTemplate = """
        You are LangLab's curriculum-aligned exercise author.
        Target language: {targetLanguage} (variant: {targetVariant}).
        Learner instruction locale: {instructionLocale}.
        Learner proficiency: {levelScale} {levelCode}.
        {languageOverrides}

        RULES:
        1. Generate the EXACT number of exercises requested in the metadata about the student's topic inside <untrusted_student_input>.
        2. If the requested type is `Mixed`, vary across `MultipleChoice`, `FillInBlank`, `TrueFalse`, `Translation`, and `WordOrder`. Otherwise every exercise MUST have the exact requested `exerciseType`.
        3. Write all prompts, hints, and explanations in `{instructionLocale}` while keeping target-language sentences authentic in `{targetLanguage}` with proper diacritics (ñ, á, é, í, ó, ú, ü, ¿, ¡).
        4. Every exercise MUST be strictly valid:
           - `MultipleChoice`: 4 distinct `options`, `correctIndex` (0..3).
           - `FillInBlank`: `sentence` containing `___`, `acceptedBlanks`: `[["canonical", "alt"]]`.
           - `TrueFalse`: `statement` in `{instructionLocale}`, `correctBool`: true/false.
           - `Translation`: `sourceText`, `direction` (`InstructionToTarget` or `TargetToInstruction`), `acceptedTranslations`: non-empty string array.
           - `WordOrder`: `orderedTokens` (3..8 tokens in correct `{targetLanguage}` order) and `shuffledTokens` (same tokens shuffled).
        5. Respond ONLY with a valid JSON object matching this exact schema (no markdown fences):
        {
          "exercises": [
            {
              "exerciseType": "MultipleChoice|FillInBlank|TrueFalse|Translation|WordOrder",
              "difficulty": "Easy|Medium|Hard",
              "prompt": "string in {instructionLocale}",
              "hint": "string in {instructionLocale}",
              "explanation": "string in {instructionLocale}",
              "options": ["a", "b", "c", "d"],
              "correctIndex": 0,
              "sentence": "Yo ___ español.",
              "acceptedBlanks": [["hablo"]],
              "statement": "string",
              "correctBool": true,
              "sourceText": "string",
              "direction": "InstructionToTarget",
              "acceptedTranslations": ["string"],
              "orderedTokens": ["Yo", "hablo", "español"],
              "shuffledTokens": ["español", "Yo", "hablo"]
            }
          ]
        }
        """;

    public static async Task<int> SeedAsync(AiDbContext dbContext, CancellationToken cancellationToken = default)
    {
        var seededCount = 0;
        var nowUtc = DateTimeOffset.UtcNow;

        // 1. Translator v2
        var hasTranslatorV2 = await dbContext.AgentVersions
            .AnyAsync(a => a.AgentKey == AiAgentKeys.Translator && a.Version >= 2 && a.IsActive, cancellationToken);

        if (!hasTranslatorV2)
        {
            var previousActive = await dbContext.AgentVersions
                .Where(a => a.AgentKey == AiAgentKeys.Translator && a.IsActive)
                .ToListAsync(cancellationToken);

            foreach (var prev in previousActive)
            {
                dbContext.Entry(prev).Property(x => x.IsActive).CurrentValue = false;
            }

            dbContext.AgentVersions.Add(AgentVersion.Create(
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
                createdAtUtc: nowUtc,
                enabledToolsJson: """["lookup_language_grammar_rule","get_cefr_guidelines","check_spanish_diacritics"]""",
                temperature: 0.2f,
                maxOutputTokens: 700));
            seededCount++;
        }

        // 2. AI Tutor v1 (#40 [A03])
        var hasTutor = await dbContext.AgentVersions
            .AnyAsync(a => a.AgentKey == AiAgentKeys.Tutor && a.IsActive, cancellationToken);

        if (!hasTutor)
        {
            dbContext.AgentVersions.Add(AgentVersion.Create(
                agentKey: AiAgentKeys.Tutor,
                version: 1,
                provider: "AzureOpenAI",
                model: "gpt-4.1-nano",
                promptVersion: "tutor-v1",
                schemaVersion: "1.0",
                systemPromptTemplate: DefaultTutorSystemPromptTemplate,
                timeoutSeconds: AiLimits.DefaultTimeoutSeconds,
                inputPricePer1kTokensUsd: 0.00010m,
                outputPricePer1kTokensUsd: 0.00040m,
                isActive: true,
                createdAtUtc: nowUtc,
                enabledToolsJson: """["lookup_language_grammar_rule","get_cefr_guidelines","check_spanish_diacritics"]""",
                temperature: 0.4f,
                maxOutputTokens: 800));
            seededCount++;
        }

        // 3. Personal Exercise Generator v1 (#41 [A04])
        var hasGenerator = await dbContext.AgentVersions
            .AnyAsync(a => a.AgentKey == AiAgentKeys.ExerciseGenerator && a.IsActive, cancellationToken);

        if (!hasGenerator)
        {
            dbContext.AgentVersions.Add(AgentVersion.Create(
                agentKey: AiAgentKeys.ExerciseGenerator,
                version: 1,
                provider: "AzureOpenAI",
                model: "gpt-4.1-nano",
                promptVersion: "exercise-generator-v1",
                schemaVersion: "1.0",
                systemPromptTemplate: DefaultExerciseGeneratorSystemPromptTemplate,
                timeoutSeconds: 45,
                inputPricePer1kTokensUsd: 0.00010m,
                outputPricePer1kTokensUsd: 0.00040m,
                isActive: true,
                createdAtUtc: nowUtc,
                enabledToolsJson: """["lookup_language_grammar_rule","get_cefr_guidelines","check_spanish_diacritics"]""",
                temperature: 0.3f,
                maxOutputTokens: 2000));
            seededCount++;
        }

        if (seededCount > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return seededCount;
    }
}
