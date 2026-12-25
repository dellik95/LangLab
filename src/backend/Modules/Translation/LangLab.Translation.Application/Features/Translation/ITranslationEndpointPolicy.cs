namespace LangLab.Translation.Application.Features.Translation;

public interface ITranslationEndpointPolicy
{
    bool IsAllowed(string provider, string? endpoint, string? region);
}
