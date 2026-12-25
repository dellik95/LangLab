using LangLab.BuildingBlocks.Domain.Constants;

namespace LangLab.BuildingBlocks.Domain.Outcomes;

public readonly record struct Success
{
    public static readonly Success Value = default;
}

public sealed record ValidationFailure(
    string Code,
    string Message,
    IReadOnlyDictionary<string, string[]> FieldErrors)
{
    public static ValidationFailure ForField(string field, string message, string code = ErrorCodes.ValidationFailed) =>
        new(code, message, new Dictionary<string, string[]> { [field] = [message] });

    public static ValidationFailure FromFields(
        IReadOnlyDictionary<string, string[]> fieldErrors,
        string code = ErrorCodes.ValidationFailed,
        string message = "One or more validation errors occurred.") =>
        new(code, message, fieldErrors);
}

public sealed record NotFoundFailure(string Code, string Message);
public sealed record ConflictFailure(string Code, string Message);
public sealed record UnauthorizedFailure(string Code, string Message);
public sealed record ForbiddenFailure(string Code, string Message);
public sealed record TooManyRequestsFailure(string Code, string Message, int RetryAfterSeconds);
public enum UpstreamErrorKind
{
    Internal = 0,
    BadGateway = 1,
    ServiceUnavailable = 2,
    GatewayTimeout = 3
}

public sealed record UnexpectedFailure(
    string Code,
    string Message,
    UpstreamErrorKind Kind = UpstreamErrorKind.Internal);

public union DomainFailure(
    ValidationFailure,
    NotFoundFailure,
    ConflictFailure,
    UnauthorizedFailure,
    ForbiddenFailure,
    TooManyRequestsFailure,
    UnexpectedFailure);

public union Outcome<TValue>(TValue, DomainFailure)
    where TValue : notnull;

public union CommandOutcome(Success, DomainFailure);

public static class DomainFailureExtensions
{
    public static string GetCode(this DomainFailure failure) =>
        failure.Value switch
        {
            ValidationFailure f => f.Code,
            NotFoundFailure f => f.Code,
            ConflictFailure f => f.Code,
            UnauthorizedFailure f => f.Code,
            ForbiddenFailure f => f.Code,
            TooManyRequestsFailure f => f.Code,
            UnexpectedFailure f => f.Code,
            _ => "unexpected_error"
        };

    public static string GetMessage(this DomainFailure failure) =>
        failure.Value switch
        {
            ValidationFailure f => f.Message,
            NotFoundFailure f => f.Message,
            ConflictFailure f => f.Message,
            UnauthorizedFailure f => f.Message,
            ForbiddenFailure f => f.Message,
            TooManyRequestsFailure f => f.Message,
            UnexpectedFailure f => f.Message,
            _ => "Unexpected error."
        };
}
