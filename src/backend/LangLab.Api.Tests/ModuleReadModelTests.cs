using LangLab.Ai.Contracts;
using LangLab.Ai.Infrastructure.Persistence;
using LangLab.Api.Analytics;
using LangLab.Api.Health;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.Billing.Infrastructure.Persistence;
using LangLab.Community.Infrastructure.Persistence;
using LangLab.Content.Contracts;
using LangLab.Content.Infrastructure.Persistence;
using LangLab.Knowledge.Infrastructure.Persistence;
using LangLab.Notifications.Infrastructure.Persistence;
using LangLab.Placement.Infrastructure.Persistence;
using LangLab.Speech.Infrastructure.Health;
using LangLab.Speech.Infrastructure.Persistence;
using LangLab.Identity.Infrastructure.Persistence;
using LangLab.Translation.Contracts;
using LangLab.Translation.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.MsSql;
using Xunit;

namespace LangLab.Api.Tests;

[Trait(TestCategories.Category, TestCategories.Integration)]
public sealed class ModuleReadModelTests
{
    [Fact]
    public async Task AdminReportsComposeModuleQueriesAgainstSqlServer()
    {
        await using var sql = TestContainers.CreateSqlServer();
        await sql.StartAsync();
        await using var app = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.UseSetting("ConnectionStrings:DefaultConnection", sql.GetConnectionString())
                .UseSetting("Speech:Provider", "Disabled")
                .UseSetting("Smtp:Host", "127.0.0.1")
                .UseSetting("Smtp:Port", "1")
                .UseSetting("ConnectionStrings:Redis", ""));
        using var scope = app.Services.CreateScope();
        var services = scope.ServiceProvider;
        await services.GetRequiredService<IdentityDbContext>().Database.MigrateAsync();
        await services.GetRequiredService<NotificationsDbContext>().Database.MigrateAsync();
        await services.GetRequiredService<ContentDbContext>().Database.MigrateAsync();
        await services.GetRequiredService<PlacementDbContext>().Database.MigrateAsync();
        await services.GetRequiredService<SpeechDbContext>().Database.MigrateAsync();
        await services.GetRequiredService<CommunityDbContext>().Database.MigrateAsync();
        await services.GetRequiredService<AiDbContext>().Database.MigrateAsync();
        await services.GetRequiredService<KnowledgeDbContext>().Database.MigrateAsync();
        await services.GetRequiredService<TranslationDbContext>().Database.MigrateAsync();
        await services.GetRequiredService<BillingDbContext>().Database.MigrateAsync();

        var overview = await services.GetRequiredService<AdminAnalyticsService>().GetOverviewAsync("7d", "es");
        Assert.Equal(7, overview.DailySeries.Count);
        Assert.Equal(0d, Assert.Single(overview.Kpis, k => k.Key == "aiRequests").Value);
        var reader = services.GetRequiredService<SystemOperationsReader>();
        var report = await reader.GetHealthAsync(default);
        Assert.Equal(HealthStatusValues.Degraded, report.OverallStatus);
        Assert.Contains(report.Dependencies, d => d.Name == SpeechDependencyHealthProbe.SpeechName
            && d.Status == HealthStatusValues.Disabled);
        using var client = app.CreateClient();
        using var ready = await client.GetAsync(ApiRoutes.HealthReady);
        Assert.True(ready.IsSuccessStatusCode);
        var storage = await reader.GetStorageAsync(default);
        Assert.True(storage.CheckedAtUtc >= report.CheckedAtUtc);
        Assert.Equal(await services.GetRequiredService<ContentDbContext>().Courses.CountAsync(), storage.CoursesCount);
        await services.GetRequiredService<ITranslationOperations>().GetProviderStatusesAsync(default);
        Assert.Null(await services.GetRequiredService<IPublicDemoReader>().GetDemoAsync("unknown", default));
        await foreach (var lesson in services.GetRequiredService<ILessonIndexSource>().ReadLessonsForIndexAsync(default))
            Assert.NotEqual(Guid.Empty, lesson.LessonId);
    }
}
