using System.Text.Json;
using LangLab.BuildingBlocks.Presentation.Http;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Identity.Application.Features.AdminUsers;
using LangLab.Identity.Contracts;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Infrastructure.Persistence;
using LangLab.Identity.Infrastructure.Repositories;
using LangLab.Identity.Infrastructure.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LangLab.Api.Tests;

public sealed class EntitlementEnforcementTests
{
    private sealed class StubCurrentUser(Guid? userId) : ICurrentUser
    {
        public Guid? UserId { get; } = userId;
        public string? Email => "test@langlab.local";
        public bool IsAuthenticated => UserId.HasValue;
        public IReadOnlyCollection<string> Roles => [];
        public bool IsInRole(string role) => false;
    }

    private sealed class StubClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow => now;
    }

    private static IdentityDbContext CreateIdentityDb() =>
        new(new DbContextOptionsBuilder<IdentityDbContext>()
            .UseInMemoryDatabase($"entitlements_{Guid.NewGuid():N}")
            .Options);

    private static async Task<User> SeedUserAsync(
        IdentityDbContext db,
        string email,
        string planCode,
        bool isAdmin = false)
    {
        var hasher = new AspNetPasswordHasherService();
        var user = User.Register(
            (Email)Email.Create(email).Value!,
            hasher.HashPassword("StrongPass123!"),
            email.Split('@')[0],
            DefaultLocales.Ukrainian,
            DefaultLocales.Spanish);
        user.ConfirmEmail(DateTimeOffset.UtcNow);
        user.ChangePlan(planCode);

        if (!await db.Roles.AnyAsync(r => r.Id == IdentityRoleIds.Student))
        {
            db.Roles.AddRange(
                Role.Create(IdentityRoleIds.Student, IdentityRoles.Student, IdentityRoleNames.StudentDisplayName),
                Role.Create(IdentityRoleIds.Administrator, IdentityRoles.Administrator, IdentityRoleNames.AdministratorDisplayName));
        }

        user.AssignRole(isAdmin ? IdentityRoleIds.Administrator : IdentityRoleIds.Student);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    [Theory]
    [InlineData(EntitlementKeys.AiTutor)]
    [InlineData(EntitlementKeys.AiExerciseGenerator)]
    [InlineData(EntitlementKeys.AiTranslator)]
    [InlineData(EntitlementKeys.AiRoleplay)]
    [InlineData(EntitlementKeys.AiWritingReview)]
    [InlineData(EntitlementKeys.AiPronunciation)]
    [InlineData(EntitlementKeys.SpeechNeuralTts)]
    [InlineData(EntitlementKeys.AnalyticsAdvanced)]
    [InlineData(EntitlementKeys.MobileOffline)]
    public async Task RequireEntitlementFilter_FreeUser_Returns403WithEntitlementRequiredCode(string entitlementKey)
    {
        await using var db = CreateIdentityDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var user = await SeedUserAsync(db, "free@langlab.local", PlanCodes.Free);
        var checker = new UserEntitlementChecker(db, cache);

        var services = new ServiceCollection()
            .AddSingleton<ICurrentUser>(new StubCurrentUser(user.Id))
            .AddSingleton<IEntitlementChecker>(checker)
            .AddLogging()
            .BuildServiceProvider();

        var httpContext = new DefaultHttpContext
        {
            RequestServices = services,
            TraceIdentifier = "trace-entitlement-403"
        };
        httpContext.Request.Path = "/api/ai/conversations";
        httpContext.Response.Body = new MemoryStream();

        var filter = new RequireEntitlementEndpointFilter(entitlementKey);
        var invokedNext = false;
        var invocationContext = new DefaultEndpointFilterInvocationContext(httpContext);

        var rawResult = await filter.InvokeAsync(invocationContext, _ =>
        {
            invokedNext = true;
            return ValueTask.FromResult<object?>(Results.Ok());
        });

        Assert.False(invokedNext);
        var result = Assert.IsAssignableFrom<IResult>(rawResult);
        await result.ExecuteAsync(httpContext);

        Assert.Equal(StatusCodes.Status403Forbidden, httpContext.Response.StatusCode);
        Assert.StartsWith("application/problem+json", httpContext.Response.ContentType, StringComparison.OrdinalIgnoreCase);

        httpContext.Response.Body.Position = 0;
        using var doc = await JsonDocument.ParseAsync(httpContext.Response.Body);
        var root = doc.RootElement;
        Assert.Equal(EntitlementKeys.EntitlementRequiredErrorCode, root.GetProperty("code").GetString());
        Assert.Equal(entitlementKey, root.GetProperty("requiredEntitlement").GetString());
        Assert.Equal("Pro", root.GetProperty("requiredPlan").GetString());
        Assert.Equal(PlanCodes.Free, root.GetProperty("currentPlan").GetString());
        Assert.Equal("trace-entitlement-403", root.GetProperty("traceId").GetString());
    }

    [Theory]
    [InlineData(EntitlementKeys.CoursesAllLevels)]
    [InlineData(EntitlementKeys.PracticeUnlimited)]
    [InlineData(EntitlementKeys.VocabTapTranslate)]
    [InlineData(EntitlementKeys.SrsFlashcards)]
    public async Task RequireEntitlementFilter_FreeUser_AllowsCoreCourseAndLearningEntitlements(string entitlementKey)
    {
        await using var db = CreateIdentityDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var user = await SeedUserAsync(db, $"core-{entitlementKey}@langlab.local", PlanCodes.Free);
        var checker = new UserEntitlementChecker(db, cache);

        var services = new ServiceCollection()
            .AddSingleton<ICurrentUser>(new StubCurrentUser(user.Id))
            .AddSingleton<IEntitlementChecker>(checker)
            .AddLogging()
            .BuildServiceProvider();

        var httpContext = new DefaultHttpContext { RequestServices = services };
        var filter = new RequireEntitlementEndpointFilter(entitlementKey);
        var invokedNext = false;

        var rawResult = await filter.InvokeAsync(
            new DefaultEndpointFilterInvocationContext(httpContext),
            _ =>
            {
                invokedNext = true;
                return ValueTask.FromResult<object?>(Results.Ok("allowed"));
            });

        Assert.True(invokedNext);
        Assert.NotNull(rawResult);
    }

    [Theory]
    [InlineData(PlanCodes.Pro, false)]
    [InlineData(PlanCodes.Ultra, false)]
    [InlineData(PlanCodes.Team, false)]
    [InlineData(PlanCodes.Free, true)]
    public async Task RequireEntitlementFilter_PremiumTeamOrAdmin_AllowsAccess(string planCode, bool isAdmin)
    {
        await using var db = CreateIdentityDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var user = await SeedUserAsync(db, $"allowed-{planCode}-{isAdmin}@langlab.local", planCode, isAdmin);
        var checker = new UserEntitlementChecker(db, cache);

        var services = new ServiceCollection()
            .AddSingleton<ICurrentUser>(new StubCurrentUser(user.Id))
            .AddSingleton<IEntitlementChecker>(checker)
            .AddLogging()
            .BuildServiceProvider();

        var httpContext = new DefaultHttpContext { RequestServices = services };
        var filter = new RequireEntitlementEndpointFilter(EntitlementKeys.AiTutor);
        var invokedNext = false;

        var rawResult = await filter.InvokeAsync(
            new DefaultEndpointFilterInvocationContext(httpContext),
            _ =>
            {
                invokedNext = true;
                return ValueTask.FromResult<object?>(Results.Ok("allowed"));
            });

        Assert.True(invokedNext);
        Assert.NotNull(rawResult);
    }

    [Fact]
    public async Task AdminUsersHandler_UpdatePlanCode_PersistsPlanAndInvalidatesEntitlementCache()
    {
        await using var db = CreateIdentityDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var admin = await SeedUserAsync(db, "admin@langlab.local", PlanCodes.Pro, isAdmin: true);
        var student = await SeedUserAsync(db, "student@langlab.local", PlanCodes.Free, isAdmin: false);

        var checker = new UserEntitlementChecker(db, cache);

        // Prime cache with Free entitlements
        var before = await checker.CheckAsync(student.Id, EntitlementKeys.AiTutor);
        Assert.False(before.IsAllowed);
        Assert.Equal(PlanCodes.Free, before.CurrentPlanCode);

        // Upgrade user plan via AdminUsersHandler
        var repo = new AdminUserRepository(db);
        var handler = new UpdateAdminUserCommandHandler(repo, new StubClock(DateTimeOffset.UtcNow), checker);

        var outcome = await handler.HandleAsync(
            student.Id,
            new UpdateAdminUserRequest(
                Role: null,
                Status: null,
                ExpectedCredentialsVersion: student.CredentialsVersion,
                PlanCode: PlanCodes.Pro),
            admin.Id,
            traceId: "trace-plan-upgrade");

        var updated = Assert.IsType<AdminUserSummaryDto>(outcome.Value);
        Assert.Equal(PlanCodes.Pro, updated.PlanCode);

        // Entitlement cache must be invalidated immediately so Premium access works right away
        var after = await checker.CheckAsync(student.Id, EntitlementKeys.AiTutor);
        Assert.True(after.IsAllowed);
        Assert.Equal(PlanCodes.Pro, after.CurrentPlanCode);

        // Team-only feature remains denied on Premium
        var teamCheck = await checker.CheckAsync(student.Id, EntitlementKeys.TeamManage);
        Assert.False(teamCheck.IsAllowed);
        Assert.Equal("Team", teamCheck.RequiredPlan);
    }
}
