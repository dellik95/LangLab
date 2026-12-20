using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace LangLab.Identity.Infrastructure.Security;

internal sealed class ValidateJwtOptions(IHostEnvironment environment) : IValidateOptions<JwtOptions>
{
    private const int MinimumSigningKeyLength = 32;

    public ValidateOptionsResult Validate(string? name, JwtOptions options)
    {
        var errors = new ValidateOptionsResultBuilder();
        if (string.IsNullOrWhiteSpace(options.Issuer) || string.IsNullOrWhiteSpace(options.Audience))
            errors.AddError("Jwt:Issuer and Jwt:Audience are required.");
        if (string.IsNullOrWhiteSpace(options.SigningKey) || options.SigningKey.Length < MinimumSigningKeyLength
            || (options.SigningKey == JwtOptions.DefaultDevSigningKey && !environment.IsDevelopment()
                && !environment.IsEnvironment("Testing")))
            errors.AddError("Jwt:SigningKey requires at least 32 characters and a dedicated secret outside Development/Testing.");
        if (options.AccessTokenMinutes <= 0 || options.RefreshTokenDays <= 0)
            errors.AddError("JWT lifetimes must be positive.");
        return errors.Build();
    }
}
