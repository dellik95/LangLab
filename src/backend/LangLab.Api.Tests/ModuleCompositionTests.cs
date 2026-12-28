using LangLab.Ai.Infrastructure.Persistence;
using LangLab.Billing.Infrastructure.Persistence;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Community.Infrastructure.Persistence;
using LangLab.Content.Infrastructure.Persistence;
using LangLab.Identity.Contracts;
using LangLab.Identity.Contracts.Privacy;
using LangLab.Identity.Infrastructure.Persistence;
using LangLab.Knowledge.Contracts;
using LangLab.Knowledge.Infrastructure.Persistence;
using LangLab.Notifications.Infrastructure.Persistence;
using LangLab.Placement.Contracts;
using LangLab.Placement.Infrastructure.Persistence;
using LangLab.Speech.Contracts;
using LangLab.Speech.Infrastructure.Persistence;
using LangLab.Translation.Contracts;
using LangLab.Translation.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LangLab.Api.Tests;

public sealed class ModuleCompositionTests
{
    [Fact]
    public void Host_ResolvesAllTenModulesWithStrictScopeAndBuildValidation()
    {
        using var app = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseDefaultServiceProvider((_, options) =>
            {
                options.ValidateScopes = true;
                options.ValidateOnBuild = true;
            });
        });

        using var scope = app.Services.CreateScope();
        var sp = scope.ServiceProvider;

        // 1. All 10 module DbContexts resolve cleanly
        DbContext[] contexts =
        [
            sp.GetRequiredService<IdentityDbContext>(),
            sp.GetRequiredService<NotificationsDbContext>(),
            sp.GetRequiredService<ContentDbContext>(),
            sp.GetRequiredService<PlacementDbContext>(),
            sp.GetRequiredService<SpeechDbContext>(),
            sp.GetRequiredService<CommunityDbContext>(),
            sp.GetRequiredService<AiDbContext>(),
            sp.GetRequiredService<KnowledgeDbContext>(),
            sp.GetRequiredService<TranslationDbContext>(),
            sp.GetRequiredService<BillingDbContext>()
        ];
        Assert.Equal(10, contexts.Length);

        // 2. All 10 GDPR retention handlers are registered
        var retentionModules = sp.GetServices<IDataRetentionHandler>()
            .Select(h => h.ModuleName)
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(
            ["Ai", "Billing", "Community", "Content", "Identity", "Knowledge", "Notifications", "Placement", "Speech", "Translation"],
            retentionModules);

        // 3. Cross-module contracts and health probes resolve cleanly
        Assert.NotNull(sp.GetRequiredService<ISpeechSynthesizer>());
        Assert.NotNull(sp.GetRequiredService<INotificationRecipientReader>());
        Assert.NotNull(sp.GetRequiredService<IEmailSender>());
        Assert.NotNull(sp.GetRequiredService<IPlacementAssessor>());
        Assert.NotNull(sp.GetRequiredService<IKnowledgeRetriever>());
        Assert.NotNull(sp.GetRequiredService<IContextualTranslator>());
        Assert.NotNull(sp.GetRequiredService<ITranslationOperations>());
        var probes = sp.GetServices<IModuleDependencyHealthProbe>().ToArray();
        Assert.True(probes.Length >= 4, $"Expected at least 4 module health probes, found {probes.Length}.");
    }
}
