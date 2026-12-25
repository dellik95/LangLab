using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LangLab.Billing.Application;
using LangLab.Billing.Application.Features.Checkout.CreateCheckoutSession;
using LangLab.Billing.Application.Features.Checkout.GetBillingStatus;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Infrastructure.Security;
using LangLab.TestFixtures;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace LangLab.Api.Tests;

public sealed partial class BillingWebhookSqlTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CheckoutApi_RequiresOneKey_ReplaysSuccess_AndRejectsChangedPlan(bool embedded)
    {
        var catalog = embedded ? "EmbeddedCheckoutApi" : "CheckoutApi";
        const string publishableKey = "pk_test_checkout";
        const string clientSecret = "cs_http_secret_fixture";
        const string email = "checkout@example.org";
        const string password = "OnlyForTest_927!";
        const string route = "/api/billing/checkout";
        const string header = "Idempotency-Key";
        await using var billing = database.Open(catalog: catalog);
        await billing.Database.MigrateAsync();
        await using (var identity = database.OpenIdentity(catalog: catalog))
        {
            await identity.Database.MigrateAsync();
            var user = User.Register(Email.FromTrusted(email), new AspNetPasswordHasherService().HashPassword(password), "student", "en", "es");
            user.ConfirmEmail(DateTimeOffset.UtcNow);
            user.AssignRole(IdentityRoleIds.Student);
            identity.Users.Add(user);
            await identity.SaveChangesAsync();
        }

        var calls = 0;
        var reads = 0;
        using var stripe = new StripeRequests(async (message, ct) =>
        {
            if (message.Method == HttpMethod.Post)
            {
                calls++;
                if (!embedded) return SessionResponse("cs_http");
                var form = System.Web.HttpUtility.ParseQueryString(await message.Content!.ReadAsStringAsync(ct));
                Assert.Equal("embedded_page", form["ui_mode"]);
                Assert.Equal("if_required", form["redirect_on_completion"]);
                Assert.Contains("/pricing/success?session_id={CHECKOUT_SESSION_ID}", form["return_url"]);
                Assert.Null(form["success_url"]);
                Assert.Null(form["cancel_url"]);
                Assert.Equal("#1c1715", form["branding_settings[background_color]"]);
            }
            else
            {
                Assert.Equal(HttpMethod.Get, message.Method);
                Assert.Equal("/v1/checkout/sessions/cs_http", message.RequestUri!.AbsolutePath);
                reads++;
            }
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { id = "cs_http", ui_mode = "embedded_page", status = "open", client_secret = clientSecret })
            };
        });
        await using var app = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:DefaultConnection", billing.Database.GetConnectionString());
            builder.UseSetting("ConnectionStrings:Redis", string.Empty);
            builder.UseSetting("Billing:Provider", "disabled");
            builder.ConfigureServices(services =>
                services.RemoveAll<IPaymentGateway>().AddSingleton<IPaymentGateway>(StripeFixture.Gateway(stripe, publishableKey)));
        });
        using var client = app.CreateClient();
        using var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        login.EnsureSuccessStatusCode();
        var token = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var plans = await client.GetFromJsonAsync<BillingPlanDto[]>("/api/billing/plans");
        Assert.NotNull(plans);
        Assert.Equal(["free", "pro", "ultra", "team"], plans.Select(p => p.Code));
        Assert.Equal([0, 100_000, 300_000, 500_000], plans.Select(p => p.MonthlyTokensPerAgent));
        Assert.Equal([0, 999, 1999, 0], plans.Select(p => p.MonthlyPriceCents));
        Assert.Equal([0, 9588, 19188, 0], plans.Select(p => p.AnnualPriceCents));
        Assert.Equal("team", Assert.Single(plans, p => p.RequiresQuote).Code);
        Assert.Equal("team", Assert.Single(plans, p => p.Entitlements["team.manage"]).Code);
        var checkout = new CreateCheckoutRequest("pro", "monthly", "DE", Embedded: embedded, DarkMode: embedded);
        using var missing = await client.PostAsJsonAsync(route, checkout);
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        client.DefaultRequestHeaders.Add(header, ["one", "two"]);
        using var ambiguous = await client.PostAsJsonAsync(route, checkout);
        Assert.Equal(HttpStatusCode.BadRequest, ambiguous.StatusCode);
        Assert.Equal(0, calls);
        client.DefaultRequestHeaders.Remove(header);
        client.DefaultRequestHeaders.Add(header, "team-quote");
        using var quote = await client.PostAsJsonAsync(route, checkout with { PlanCode = "Team" });
        Assert.Equal(HttpStatusCode.BadRequest, quote.StatusCode);
        Assert.Contains("billing.quote_required", await quote.Content.ReadAsStringAsync());
        Assert.Equal(0, calls);
        Assert.Empty(await billing.CheckoutIntents.ToListAsync());
        client.DefaultRequestHeaders.Remove(header);
        client.DefaultRequestHeaders.Add(header, "http-checkout");
        using var success = await client.PostAsJsonAsync(route, checkout);
        success.EnsureSuccessStatusCode();
        using var replay = await client.PostAsJsonAsync(route, checkout);
        replay.EnsureSuccessStatusCode();
        Assert.True(success.Headers.CacheControl?.NoStore);
        var response = await success.Content.ReadFromJsonAsync<CheckoutSessionResponseDto>();
        Assert.Equal(response, await replay.Content.ReadFromJsonAsync<CheckoutSessionResponseDto>());
        if (embedded)
        {
            Assert.Null(response!.CheckoutUrl);
            Assert.Equal(new EmbeddedCheckoutDto(publishableKey, clientSecret), response.EmbeddedCheckout);
            Assert.DoesNotContain(clientSecret, response.ToString());
        }
        else Assert.Null(response!.EmbeddedCheckout);
        using var changedMode = await client.PostAsJsonAsync(route, checkout with { Embedded = !embedded });
        Assert.Equal(HttpStatusCode.Conflict, changedMode.StatusCode);
        using var conflict = await client.PostAsJsonAsync(route, checkout with { PlanCode = "team" });
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.Equal(1, calls);
        Assert.Equal(embedded ? 1 : 0, reads);
        var intent = await billing.CheckoutIntents.SingleAsync();
        if (embedded) Assert.Null(intent.CheckoutUrl);
        Assert.Equal(1, await billing.WithdrawalConsents.CountAsync());

        using var matched = await client.GetAsync("/api/me/subscription?checkoutSessionId=cs_http");
        matched.EnsureSuccessStatusCode();
        var pending = await matched.Content.ReadFromJsonAsync<SubscriptionDto>();
        Assert.Equal("Incomplete", pending?.Status);
        using var unrelated = await client.GetAsync("/api/me/subscription?checkoutSessionId=other");
        unrelated.EnsureSuccessStatusCode();
        Assert.True(string.IsNullOrEmpty(await unrelated.Content.ReadAsStringAsync()));
        Assert.Equal(1, calls);
    }
}
