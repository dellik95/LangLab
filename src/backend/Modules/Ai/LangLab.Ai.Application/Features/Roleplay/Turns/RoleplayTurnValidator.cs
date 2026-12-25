using LangLab.Ai.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Ai.Application.Features.Roleplay.Turns;

internal static class RoleplayTurnValidator
{
    internal static ValidationFailure? ValidateContent(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return ValidationFailure.ForField(
                "content",
                "Message content is required.",
                AiErrorCodes.TextRequired);
        }

        if (content.Length > AiLimits.TutorMessageMaxLength)
        {
            return ValidationFailure.ForField(
                "content",
                $"Message must not exceed {AiLimits.TutorMessageMaxLength} characters.",
                AiErrorCodes.TextTooLong);
        }
        return null;
    }

    internal static bool ValidateTurnOutput(RoleplayTurnOutput output) =>
        !string.IsNullOrWhiteSpace(output.Reply);
}
