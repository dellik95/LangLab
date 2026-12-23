namespace LangLab.Ai.Application.Translation;

public interface ITranslationEndpointPolicy
{
    bool IsAllowed(string provider, string? endpoint, string? region);
}
