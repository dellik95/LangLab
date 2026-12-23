using Microsoft.Extensions.Options;

namespace LangLab.Ai.Infrastructure.Options;

public sealed class SpeechAnalysisOptions
{
    public const string SectionName = "AI:SpeechAnalysis";
    public string? Endpoint { get; set; }
    public int TimeoutSeconds { get; set; } = 60;
}

internal sealed class ValidateSpeechAnalysisOptions : IValidateOptions<SpeechAnalysisOptions>
{
    public ValidateOptionsResult Validate(string? name, SpeechAnalysisOptions options)
    {
        if (options.TimeoutSeconds is < 1 or > 300)
            return ValidateOptionsResult.Fail("AI:SpeechAnalysis:TimeoutSeconds must be between 1 and 300.");
        if (!string.IsNullOrEmpty(options.Endpoint) &&
            (!Uri.TryCreate(options.Endpoint, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttp ||
             !string.IsNullOrEmpty(uri.UserInfo) || !(uri.IsLoopback || uri.Host == "speech-analysis")))
            return ValidateOptionsResult.Fail("AI:SpeechAnalysis:Endpoint must use the private speech-analysis service or loopback.");
        return ValidateOptionsResult.Success;
    }
}
