using LangLab.Speech.Application.Features.Synthesis;
using LangLab.Speech.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace LangLab.Speech.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddSpeechApplication(this IServiceCollection services)
    {
        services.AddScoped<SpeechSynthesisService>();
        services.AddScoped<ISpeechSynthesizer>(sp => sp.GetRequiredService<SpeechSynthesisService>());
        return services;
    }
}
