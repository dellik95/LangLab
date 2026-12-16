using LangLab.Api.Middleware;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Identity.Contracts;
using LangLab.Identity.Contracts.Authorization;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace LangLab.Api.Tests;

public sealed class SessionContextTests
{
    [Theory]
    [InlineData("/api/me", "?locale=uk", "en", "en", "uk")]
    [InlineData("/hubs/practice", "?locale=unsupported", "en-GB", "uk", "en")]
    [InlineData("/api/me", "", "fr", "en", "en")]
    public async Task Ui_locale_precedence_keeps_learning_language_separate(
        string path, string query, string header, string profile, string expected)
    {
        var reader = new SessionReader();
        var context = new DefaultHttpContext();
        context.Request.Path = path;
        context.Request.QueryString = new QueryString(query);
        context.Request.Headers.AcceptLanguage = header;
        var middleware = new UserSessionMiddleware(_ => Task.CompletedTask);
        foreach (var target in new[] { "es", "fr" })
        {
            var id = Guid.NewGuid();
            var scope = new Caller(id);
            reader.Profiles.Add(id, new(profile, target, "Europe/Paris"));
            await middleware.InvokeAsync(context, scope, scope, reader, reader);
            Assert.Equal(id, scope.Session?.UserId);
            Assert.Equal(expected, scope.Session?.UiLocale);
            Assert.Equal(target, scope.Session?.ActiveTargetLanguage);
        }

        Assert.Equal(2, reader.ProfileReads);
        Assert.Equal(2, reader.EntitlementReads);
    }

    [Fact]
    public async Task Anonymous_and_non_api_requests_skip_profile_and_entitlement_reads()
    {
        var reader = new SessionReader();
        var context = new DefaultHttpContext();
        var middleware = new UserSessionMiddleware(_ => Task.CompletedTask);
        var visitor = new Caller(null);
        context.Request.Path = "/api/courses";
        await middleware.InvokeAsync(context, visitor, visitor, reader, reader);
        Assert.Equal(DefaultLocales.Ukrainian, visitor.Session?.UiLocale);

        var user = new Caller(Guid.NewGuid());
        context.Request.Path = "/health";
        await middleware.InvokeAsync(context, user, user, reader, reader);
        Assert.Null(user.Session);
        Assert.Equal(0, reader.ProfileReads);
        Assert.Equal(0, reader.EntitlementReads);
    }

    private sealed class Caller(Guid? id) : ICurrentUser, IUserSessionContextInitializer
    {
        public Guid? UserId => id;
        public bool IsAuthenticated => id.HasValue;
        public string? Email => null;
        public IReadOnlyCollection<string> Roles => [];
        public bool IsInRole(string role) => false;
        public UserSessionContext? Session { get; private set; }
        public void Initialize(UserSessionContext context) => Session = context;
    }

    private sealed class SessionReader : IUserSessionProfileReader, IEntitlementChecker
    {
        public Dictionary<Guid, UserSessionProfileSnapshot> Profiles { get; } = [];
        public int ProfileReads { get; private set; }
        public int EntitlementReads { get; private set; }

        public Task<UserSessionProfileSnapshot?> GetAsync(Guid userId, CancellationToken cancellationToken)
        {
            ProfileReads++;
            return Task.FromResult(Profiles.GetValueOrDefault(userId));
        }

        public Task<UserEntitlementSnapshot> GetUserEntitlementsAsync(Guid userId, CancellationToken cancellationToken)
        {
            EntitlementReads++;
            return Task.FromResult(new UserEntitlementSnapshot(userId, PlanCodes.Free, PlanCodes.GetDisplayName(PlanCodes.Free),
                new Dictionary<string, bool>()));
        }

        public Task<EntitlementCheckResult> CheckAsync(Guid userId, string entitlementKey, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task InvalidateCacheAsync(Guid userId) => throw new NotSupportedException();
    }
}
