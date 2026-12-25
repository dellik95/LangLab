using System.Text.RegularExpressions;
using LangLab.Ai.Application.Features.ExerciseGenerator;
using LangLab.Ai.Contracts;

namespace LangLab.Ai.Infrastructure.Testing;

internal static partial class MockExercisesResponses
{
    [GeneratedRegex(@"Requested exercise count:\s*(\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex ExerciseCountRegex();

    [GeneratedRegex(@"Requested exercise type:\s*([a-zA-Z_]+)", RegexOptions.IgnoreCase)]
    private static partial Regex ExerciseTypeRegex();

    internal static ExerciseGeneratorAgentOutput Build(string userPrompt, string topic, bool isUk)
    {
        var countMatch = ExerciseCountRegex().Match(userPrompt);
        var count = countMatch.Success && int.TryParse(countMatch.Groups[1].Value, out var parsed)
            ? Math.Clamp(parsed, 1, 10)
            : 5;

        var typeMatch = ExerciseTypeRegex().Match(userPrompt);
        var requestedType = typeMatch.Success ? typeMatch.Groups[1].Value : "Mixed";
        var isMixed = string.Equals(requestedType, "Mixed", StringComparison.OrdinalIgnoreCase);

        string[] cycle = ["MultipleChoice", "FillInBlank", "TrueFalse", "Translation", "WordOrder"];
        var items = new List<GeneratedExerciseItemOutput>(count);

        for (var i = 0; i < count; i++)
        {
            var itemType = isMixed ? cycle[i % cycle.Length] : requestedType;
            var n = i + 1;
            items.Add(itemType switch
            {
                "FillInBlank" => new GeneratedExerciseItemOutput(
                    ExerciseType: "FillInBlank",
                    Difficulty: "Medium",
                    Prompt: isUk
                        ? $"({topic} #{n}) Заповніть пропуск правильною формою дієслова:"
                        : $"({topic} #{n}) Fill in the blank with the right verb form:",
                    Hint: isUk ? "Зверніть увагу на особу «yo»." : "Pay attention to the first-person singular 'yo'.",
                    Explanation: isUk
                        ? "Для «yo» у теперішньому часі дієслово «hablar» має форму «hablo»."
                        : "For 'yo' in present tense, 'hablar' conjugates as 'hablo'.",
                    Sentence: "Yo ___ español cada día.",
                    AcceptedBlanks: [["hablo"]]),

                "TrueFalse" => new GeneratedExerciseItemOutput(
                    ExerciseType: "TrueFalse",
                    Difficulty: "Easy",
                    Prompt: isUk
                        ? $"({topic} #{n}) Визначте, чи правильне твердження:"
                        : $"({topic} #{n}) Decide whether the statement is true or false:",
                    Hint: isUk ? "Згадайте правило вживання «estar»." : "Recall when 'estar' is used.",
                    Explanation: isUk
                        ? "Так! Для розташування в іспанській вживається «estar»."
                        : "Correct! Physical location in Spanish uses 'estar'.",
                    Statement: isUk
                        ? "Для опису місцезнаходження в іспанській мові використовується дієслово «estar»."
                        : "In Spanish, physical location is expressed with the verb 'estar'.",
                    CorrectBool: true),

                "Translation" => new GeneratedExerciseItemOutput(
                    ExerciseType: "Translation",
                    Difficulty: "Medium",
                    Prompt: isUk
                        ? $"({topic} #{n}) Перекладіть речення іспанською:"
                        : $"({topic} #{n}) Translate the sentence into Spanish:",
                    Hint: isUk ? "Ввічливе «будь ласка» — «por favor»." : "Polite 'please' is 'por favor'.",
                    Explanation: isUk
                        ? "Правильний варіант: «Un café con leche, por favor.»"
                        : "Natural translation: 'Un café con leche, por favor.'",
                    SourceText: isUk ? "Каву з молоком, будь ласка." : "A coffee with milk, please.",
                    Direction: "InstructionToTarget",
                    AcceptedTranslations: ["Un café con leche, por favor", "Un café con leche, por favor."]),

                "WordOrder" => new GeneratedExerciseItemOutput(
                    ExerciseType: "WordOrder",
                    Difficulty: "Medium",
                    Prompt: isUk
                        ? $"({topic} #{n}) Складіть правильне речення зі слів:"
                        : $"({topic} #{n}) Arrange the words into a correct Spanish sentence:",
                    Hint: isUk ? "Почніть із «Me»." : "Start with 'Me'.",
                    Explanation: isUk
                        ? "Правильний порядок слів: «Me gusta aprender español»."
                        : "Correct word order: 'Me gusta aprender español'.",
                    OrderedTokens: ["Me", "gusta", "aprender", "español"],
                    ShuffledTokens: ["español", "gusta", "Me", "aprender"]),

                _ => new GeneratedExerciseItemOutput(
                    ExerciseType: "MultipleChoice",
                    Difficulty: "Easy",
                    Prompt: isUk
                        ? $"({topic} #{n}) Оберіть правильну форму: «Nosotros ___ en Madrid.»"
                        : $"({topic} #{n}) Choose the correct form: \"Nosotros ___ en Madrid.\"",
                    Hint: isUk ? "Місцезнаходження + множина «nosotros»." : "Location + 'nosotros' plural.",
                    Explanation: isUk
                        ? "Для розташування використовується «estar», а для «nosotros» — «estamos»."
                        : "Location takes 'estar', and for 'nosotros' it is 'estamos'.",
                    Options: ["somos", "estamos", "son", "están"],
                    CorrectIndex: 1)
            });
        }

        return new ExerciseGeneratorAgentOutput(items);
    }
}
