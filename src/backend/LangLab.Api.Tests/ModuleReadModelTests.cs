using LangLab.Ai.Contracts;
using LangLab.Ai.Infrastructure.Persistence;
using LangLab.Api.Analytics;
using LangLab.Api.Health;
using LangLab.Api.Constants;
using LangLab.Billing.Infrastructure.Persistence;
using LangLab.Content.Contracts;
using LangLab.Content.Infrastructure.Persistence;
using LangLab.Identity.Infrastructure.Persistence;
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
        await using var sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();
        await sql.StartAsync();
        await using var app = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.UseSetting("ConnectionStrings:DefaultConnection", sql.GetConnectionString())
                .UseSetting("Speech:Provider", "OpenAiCompatible")
                .UseSetting("Speech:Endpoint", "invalid")
                .UseSetting("Smtp:Port", "0")
                .UseSetting("ConnectionStrings:Redis", ""));
        using var scope = app.Services.CreateScope();
        var services = scope.ServiceProvider;
        await services.GetRequiredService<IdentityDbContext>().Database.MigrateAsync();
        await services.GetRequiredService<ContentDbContext>().Database.MigrateAsync();
        await services.GetRequiredService<AiDbContext>().Database.MigrateAsync();
        await services.GetRequiredService<BillingDbContext>().Database.MigrateAsync();

        var overview = await services.GetRequiredService<AdminAnalyticsService>().GetOverviewAsync("7d", "es");
        Assert.Equal(7, overview.DailySeries.Count);
        Assert.Equal(0d, Assert.Single(overview.Kpis, k => k.Key == "aiRequests").Value);
        var reader = services.GetRequiredService<SystemOperationsReader>();
        var report = await reader.GetHealthAsync(default);
        Assert.Equal(HealthStatusValues.Degraded, report.OverallStatus);
        Assert.Contains(report.Dependencies, d => d.Name == OptionalDependencyChecks.Speech
            && d.Status == HealthStatusValues.Unconfigured);
        using var client = app.CreateClient();
        using var ready = await client.GetAsync(ApiRoutes.HealthReady);
        Assert.True(ready.IsSuccessStatusCode);
        var storage = await reader.GetStorageAsync(default);
        Assert.True(storage.CheckedAtUtc >= report.CheckedAtUtc);
        Assert.Equal(await services.GetRequiredService<ContentDbContext>().Courses.CountAsync(), storage.CoursesCount);
        await services.GetRequiredService<IAiOperations>().GetProviderStatusesAsync(default);
        Assert.Null(await services.GetRequiredService<IPublicDemoReader>().GetDemoAsync("unknown", default));
        await foreach (var lesson in services.GetRequiredService<ILessonIndexSource>().ReadLessonsForIndexAsync(default))
            Assert.NotEqual(Guid.Empty, lesson.LessonId);
    }
}
