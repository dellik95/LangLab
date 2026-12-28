using LangLab.Content.Domain.Constants;

namespace LangLab.Content.Application.Features.Learning.Vocabulary.Reviews;

internal static class RateReviewCardValidator
{
    internal static bool HasValidRequestId(RateReviewCardRequest request) =>
        !string.IsNullOrWhiteSpace(request.RequestId) && request.RequestId.Trim().Length <= ExerciseLimits.RequestIdMaxLength;
}
