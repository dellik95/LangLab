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
public sealed record UnexpectedFailure(string Code, string Message);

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
