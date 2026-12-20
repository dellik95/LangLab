using Microsoft.Extensions.Options;

namespace LangLab.Api.Middleware;

internal sealed class ValidateRateLimitingOptions : IValidateOptions<RateLimitingOptions>
{
    public ValidateOptionsResult Validate(string? name, RateLimitingOptions options)
    {
        var errors = new ValidateOptionsResultBuilder();
        if (options.AuthPermitLimit <= 0 || options.AuthWindowSeconds <= 0
            || options.DemoPermitLimit <= 0 || options.DemoWindowSeconds <= 0
            || options.SegmentsPerWindow <= 0)
            errors.AddError("RateLimiting permits, windows and segment counts must be positive.");
        return errors.Build();
    }
}
