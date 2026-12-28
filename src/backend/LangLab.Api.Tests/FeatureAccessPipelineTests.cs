using System.Text.Json;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Application.FeatureAccess;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Presentation.Http;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace LangLab.Api.Tests;

public sealed class FeatureAccessPipelineTests
{
    private static readonly Guid TestUserId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    private sealed class StubCurrentUser(Guid? userId) : ICurrentUser
    {
        public Guid? UserId { get; } = userId;
        public string? Email => "test@example.com";
        public bool IsAuthenticated => UserId.HasValue;
        public IReadOnlyCollection<string> Roles => [];
        public bool IsInRole(string role) => false;
    }

    private sealed class StubEntitlementChecker(string planCode, IReadOnlySet<string> allowedFeatures) : IEntitlementChecker
    {
        public Task<UserEntitlementSnapshot> GetUserEntitlementsAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new UserEntitlementSnapshot(
                userId,
                planCode,
                PlanCodes.GetDisplayName(planCode),
                EntitlementKeys.All.ToDictionary(k => k, allowedFeatures.Contains, StringComparer.OrdinalIgnoreCase)));

        public Task<EntitlementCheckResult> CheckAsync(Guid userId, string entitlementKey, CancellationToken cancellationToken = default) =>
            Task.FromResult(new EntitlementCheckResult(
                allowedFeatures.Contains(entitlementKey),
                planCode,
                PlanCodes.GetDisplayName(planCode),
                entitlementKey,
                PlanCodes.GetDisplayName(PlanCodes.Pro)));

        public Task InvalidateCacheAsync(Guid userId) => Task.CompletedTask;
    }

    private sealed class StubQuotaChecker(string resourceKey, QuotaCheckResult result) : IQuotaResourceChecker
    {
        public string ResourceKey { get; } = resourceKey;

        public Task<QuotaCheckResult> CheckAsync(
            Guid userId,
            string? scope,
            long estimatedUnits,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(result);
    }

    private sealed class CustomMaintenanceRule(int order, bool block) : IFeatureAccessRule
    {
        public int Order { get; } = order;
        public bool WasEvaluated { get; private set; }

        public Task<FeatureAccessDecision> EvaluateAsync(
            FeatureAccessContext context,
            CancellationToken cancellationToken = default)
        {
            WasEvaluated = true;
            return Task.FromResult(block
                ? FeatureAccessDecision.Deny(new FeatureAccessDenial(
                    FeatureAccessDenialKind.EntitlementRequired,
                    "custom.maintenance",
                    "Feature temporarily paused."))
                : FeatureAccessDecision.Allow());
        }
    }

    [Fact]
    public async Task Pipeline_EvaluatesRulesInOrder_AndShortCircuitsOnEntitlementBeforeQuota()
    {
        var entitlements = new StubEntitlementChecker(PlanCodes.Free, new HashSet<string>());
        var exhaustedQuota = new StubQuotaChecker(
            QuotaResourceKeys.AiTokens,
            QuotaCheckResult.Deny(QuotaResourceKeys.AiTokens, "tutor", PlanCodes.Free, 0, 0, 0, 120, QuotaErrorCodes.QuotaExceeded, "No quota"));
        var customRule = new CustomMaintenanceRule(order: 300, block: true);

        var pipeline = new FeatureAccessPipeline(
        [
            customRule,
            new QuotaBudgetRule([exhaustedQuota]),
            new SubscriptionEntitlementRule(entitlements)
        ]);

        var nextInvoked = false;
        var outcome = await pipeline.ExecuteAsync<string>(
            new FeatureAccessContext(TestUserId, EntitlementKeys.AiTutor, QuotaResourceKeys.AiTokens, "tutor"),
            _ =>
            {
                nextInvoked = true;
                return Task.FromResult<Outcome<string>>("ok");
            });

        Assert.False(nextInvoked);
        Assert.False(customRule.WasEvaluated);
        var failure = Assert.IsType<DomainFailure>(outcome.Value);
        var forbidden = Assert.IsType<ForbiddenFailure>(failure.Value);
        Assert.Equal(EntitlementKeys.EntitlementRequiredErrorCode, forbidden.Code);
    }

    [Fact]
    public async Task Pipeline_AllowsExtensibleCustomRulesToRunAfterBuiltInRules()
    {
        var entitlements = new StubEntitlementChecker(PlanCodes.Pro, new HashSet<string> { EntitlementKeys.AiTutor });
        var okQuota = new StubQuotaChecker(
            QuotaResourceKeys.AiTokens,
            QuotaCheckResult.Allow(QuotaResourceKeys.AiTokens, "tutor", PlanCodes.Pro, 100_000, 1_000, 99_000));
        var customRule = new CustomMaintenanceRule(order: 300, block: true);

        var pipeline = new FeatureAccessPipeline(
        [
            new SubscriptionEntitlementRule(entitlements),
            new QuotaBudgetRule([okQuota]),
            customRule
        ]);

        var decision = await pipeline.EvaluateAsync(
            new FeatureAccessContext(TestUserId, EntitlementKeys.AiTutor, QuotaResourceKeys.AiTokens, "tutor"));

        Assert.True(customRule.WasEvaluated);
        Assert.False(decision.IsAllowed);
        Assert.Equal("custom.maintenance", decision.Denial?.ErrorCode);
    }

    [Fact]
    public async Task FeatureAccessMiddleware_Returns403ProblemDetails_WhenEndpointFeatureMetadataDenied()
    {
        var entitlements = new StubEntitlementChecker(PlanCodes.Free, new HashSet<string>());
        var pipeline = new FeatureAccessPipeline([new SubscriptionEntitlementRule(entitlements)]);
        var nextCalled = false;

        var middleware = new FeatureAccessMiddleware(_ =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        });

        var context = CreateHttpContext("/api/ai/conversations", new RequiresFeatureAttribute(EntitlementKeys.AiTutor));

        await middleware.InvokeAsync(context, new StubCurrentUser(TestUserId), pipeline);

        Assert.False(nextCalled);
        Assert.Equal(StatusCodes.Status403Forbidden, context.Response.StatusCode);

        context.Response.Body.Position = 0;
        using var doc = await JsonDocument.ParseAsync(context.Response.Body);
        Assert.Equal(EntitlementKeys.EntitlementRequiredErrorCode, doc.RootElement.GetProperty("code").GetString());
        Assert.Equal(EntitlementKeys.AiTutor, doc.RootElement.GetProperty(FeatureAccessProblemDetails.RequiredEntitlementExtension).GetString());
        Assert.Equal(PlanCodes.Free, doc.RootElement.GetProperty(FeatureAccessProblemDetails.CurrentPlanExtension).GetString());
    }

    [Fact]
    public async Task FeatureAccessMiddleware_Returns429WithRetryAfter_WhenEndpointQuotaMetadataExhausted()
    {
        var entitlements = new StubEntitlementChecker(PlanCodes.Pro, new HashSet<string> { EntitlementKeys.AiTutor });
        var exhaustedQuota = new StubQuotaChecker(
            QuotaResourceKeys.AiTokens,
            QuotaCheckResult.Deny(QuotaResourceKeys.AiTokens, "tutor", PlanCodes.Pro, 100_000, 100_000, 0, 3600, QuotaErrorCodes.QuotaExceeded, "Monthly AI token allowance exhausted."));

        var pipeline = new FeatureAccessPipeline(
        [
            new SubscriptionEntitlementRule(entitlements),
            new QuotaBudgetRule([exhaustedQuota])
        ]);
        var nextCalled = false;

        var middleware = new FeatureAccessMiddleware(_ =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        });

        var context = CreateHttpContext(
            "/api/ai/conversations/123/messages",
            new RequiresFeatureAttribute(EntitlementKeys.AiTutor),
            new RequiresQuotaAttribute(QuotaResourceKeys.AiTokens, "tutor"));

        await middleware.InvokeAsync(context, new StubCurrentUser(TestUserId), pipeline);

        Assert.False(nextCalled);
        Assert.Equal(StatusCodes.Status429TooManyRequests, context.Response.StatusCode);
        Assert.Equal("3600", context.Response.Headers.RetryAfter.ToString());

        context.Response.Body.Position = 0;
        using var doc = await JsonDocument.ParseAsync(context.Response.Body);
        Assert.Equal(QuotaErrorCodes.QuotaExceeded, doc.RootElement.GetProperty("code").GetString());
        Assert.Equal(QuotaResourceKeys.AiTokens, doc.RootElement.GetProperty(FeatureAccessProblemDetails.QuotaResourceExtension).GetString());
        Assert.Equal("tutor", doc.RootElement.GetProperty(FeatureAccessProblemDetails.QuotaScopeExtension).GetString());
        Assert.Equal(100_000, doc.RootElement.GetProperty(FeatureAccessProblemDetails.QuotaLimitExtension).GetInt64());
        Assert.Equal(0, doc.RootElement.GetProperty(FeatureAccessProblemDetails.QuotaRemainingExtension).GetInt64());
    }

    [Fact]
    public async Task FeatureAccessMiddleware_CallsNext_WhenFeatureAndQuotaPass()
    {
        var entitlements = new StubEntitlementChecker(PlanCodes.Pro, new HashSet<string> { EntitlementKeys.AiTutor });
        var okQuota = new StubQuotaChecker(
            QuotaResourceKeys.AiTokens,
            QuotaCheckResult.Allow(QuotaResourceKeys.AiTokens, "tutor", PlanCodes.Pro, 100_000, 5_000, 95_000));

        var pipeline = new FeatureAccessPipeline(
        [
            new SubscriptionEntitlementRule(entitlements),
            new QuotaBudgetRule([okQuota])
        ]);
        var nextCalled = false;

        var middleware = new FeatureAccessMiddleware(_ =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        });

        var context = CreateHttpContext(
            "/api/ai/conversations/123/messages",
            new RequiresFeatureAttribute(EntitlementKeys.AiTutor),
            new RequiresQuotaAttribute(QuotaResourceKeys.AiTokens, "tutor"));

        await middleware.InvokeAsync(context, new StubCurrentUser(TestUserId), pipeline);

        Assert.True(nextCalled);
    }

    private static DefaultHttpContext CreateHttpContext(string path, params object[] metadata)
    {
        var context = new DefaultHttpContext
        {
            TraceIdentifier = "trace-feature-access"
        };
        context.Request.Path = path;
        context.Response.Body = new MemoryStream();
        context.SetEndpoint(new Endpoint(_ => Task.CompletedTask, new EndpointMetadataCollection(metadata), "TestEndpoint"));
        return context;
    }
}
