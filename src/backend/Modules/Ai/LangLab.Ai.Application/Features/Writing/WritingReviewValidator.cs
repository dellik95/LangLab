using LangLab.Ai.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Ai.Application.Features.Writing;

internal static class WritingReviewValidator
{
    internal static ValidationFailure? Validate(string sourceText, string targetLang)
    {
        if (sourceText.Length < AiLimits.WritingTextMinLength)
        {
            return ValidationFailure.ForField(
                "sourceText",
                $"Please enter at least {AiLimits.WritingTextMinLength} characters to review.",
                AiErrorCodes.TextRequired);
        }

        if (sourceText.Length > AiLimits.WritingTextMaxLength)
        {
            return ValidationFailure.ForField(
                "sourceText",
                $"Text must not exceed {AiLimits.WritingTextMaxLength} characters.",
                AiErrorCodes.TextTooLong);
        }

        if (!string.Equals(targetLang, "es", StringComparison.OrdinalIgnoreCase))
        {
            return ValidationFailure.ForField(
                "targetLanguage",
                $"Unsupported target language '{targetLang}'.",
                AiErrorCodes.InvalidLanguagePair);
        }

        return null;
    }
}
