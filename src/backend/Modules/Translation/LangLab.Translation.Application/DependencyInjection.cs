using LangLab.Translation.Application.Features.Translation;
using LangLab.Translation.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace LangLab.Translation.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddTranslationApplication(this IServiceCollection services)
    {
        services.AddScoped<GetTranslationProvidersQueryHandler>();
        services.AddScoped<SetTranslationProviderCommandHandler>();
        services.AddScoped<GetTranslationProviderHistoryQueryHandler>();
        services.AddScoped<RollbackTranslationProviderCommandHandler>();
        services.AddScoped<PreviewTranslationRouteQueryHandler>();
        services.AddSingleton<ITranslationDelay>(SystemTranslationDelay.Instance);
        services.AddScoped<CreateStandardTranslationCommandHandler>();
        services.AddScoped<TranslationRevisionEditor>();
        services.AddScoped<EditTranslationCommandHandler>();
        services.AddScoped<RegenerateTranslationCommandHandler>();
        services.AddScoped<InvalidateTranslationCommandHandler>();
        services.AddScoped<SearchTranslationsQueryHandler>();
        services.AddScoped<GetTranslationUsageQueryHandler>();
        services.AddScoped<GetTranslationRevisionHistoryQueryHandler>();
        services.AddScoped<GuestTranslation>();
        services.AddScoped<ResolveTranslationBatchCommandHandler>();
        services.AddScoped<GetTranslationHistoryQueryHandler>();
        services.AddScoped<DeleteHistoryItemCommandHandler>();
        services.AddScoped<TranslationPolicy>();
        services.AddScoped<TranslationGeneration>();
        services.AddScoped<IContextualTranslator>(sp => sp.GetRequiredService<ResolveTranslationBatchCommandHandler>());
        return services;
    }
}
