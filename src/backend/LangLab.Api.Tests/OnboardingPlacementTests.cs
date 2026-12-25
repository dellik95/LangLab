using LangLab.Ai.Infrastructure.Persistence;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Infrastructure.Persistence;
using LangLab.Identity.Infrastructure.Persistence;
using LangLab.Placement.Application.Features.Placement;
using LangLab.Placement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.MsSql;
using Xunit;

namespace LangLab.Api.Tests;

[Trait(TestCategories.Category, TestCategories.Integration)]
public sealed class OnboardingPlacementTests
{
    [Fact]
    public async Task ResumedSqlAttempt_AssessesAllAnswersAndPersistsRecommendation()
    {
        await using var sql = TestContainers.CreateSqlServer();
        await sql.StartAsync();
        await using var app = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:DefaultConnection", sql.GetConnectionString());
            builder.UseSetting("AI:Provider", Environment.GetEnvironmentVariable("LANGLAB_LIVE_PLACEMENT") == "1" ? "AzureAI" : "Mock");
        });
        var user = Guid.NewGuid();
        PlacementAttemptDto attempt;
        using (var scope = app.Services.CreateScope())
        {
            var identity = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
            await identity.Database.MigrateAsync();
            var content = scope.ServiceProvider.GetRequiredService<ContentDbContext>();
            await content.Database.MigrateAsync();
            var placement = scope.ServiceProvider.GetRequiredService<PlacementDbContext>();
            await placement.Database.MigrateAsync();
            Assert.False(placement.Database.HasPendingModelChanges());
            var ai = scope.ServiceProvider.GetRequiredService<AiDbContext>();
            await ai.Database.MigrateAsync();
            await AiAgentSeeder.SeedAsync(ai);
            attempt = Assert.IsType<PlacementAttemptDto>((await scope.ServiceProvider.GetRequiredService<StartOrResumePlacementAttemptCommandHandler>()
                .HandleAsync(user, new("es", "uk"))).Value);
        }
        while (attempt.NextQuestion is { } q)
        {
            using var scope = app.Services.CreateScope();
            var handler = scope.ServiceProvider.GetRequiredService<SubmitPlacementAnswerCommandHandler>();
            var submission = q.Options.Count > 0 ? new SubmitPlacementAnswerRequest(q.Id, 0)
                : new(q.Id, ResponseText: "Consideraría ambas opciones antes de tomar una decisión.");
            attempt = Assert.IsType<PlacementAttemptDto>((await handler.HandleAsync(user, attempt.AttemptId, submission)).Value);
        }
        for (var read = 0; read < 2; read++)
        {
            using var scope = app.Services.CreateScope();
            var handler = scope.ServiceProvider.GetRequiredService<FinishPlacementAttemptCommandHandler>();
            var result = (await handler.HandleAsync(user, attempt.AttemptId, new("Estudio español."))).Value;
            Assert.True(result is not DomainFailure, result is DomainFailure error ? error.GetMessage() : null);
            var completed = Assert.IsType<PlacementAttemptDto>(result);
            Assert.True(completed.UsedAiEvaluation);
            Assert.NotEmpty(completed.RecommendedLevel!);
            Assert.NotEmpty(completed.Summary!);
            var ai = scope.ServiceProvider.GetRequiredService<AiDbContext>();
            Assert.Equal(1, await ai.UsageReservations.CountAsync(r => r.UserId == user));
        }
    }
}
