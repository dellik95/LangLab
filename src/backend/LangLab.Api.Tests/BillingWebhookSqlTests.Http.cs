using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LangLab.Billing.Application;
using LangLab.Billing.Application.Checkout;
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
    [Fact]
    public async Task CheckoutApi_RequiresOneKey_ReplaysSuccess_AndRejectsChangedPlan()
    {
        const string catalog = "CheckoutApi";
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
        using var stripe = new StripeRequests((_, _) =>
        {
            calls++;
            return Task.FromResult(SessionResponse("cs_http"));
        });
        await using var app = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:DefaultConnection", billing.Database.GetConnectionString());
            builder.UseSetting("ConnectionStrings:Redis", string.Empty);
            builder.UseSetting("Billing:Provider", "disabled");
            builder.ConfigureServices(services =>
                services.RemoveAll<IPaymentGateway>().AddSingleton<IPaymentGateway>(StripeFixture.Gateway(stripe)));
        });
        using var client = app.CreateClient();
        using var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        login.EnsureSuccessStatusCode();
        var token = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var checkout = new CreateCheckoutRequest("premium", "monthly", "DE");
        using var missing = await client.PostAsJsonAsync(route, checkout);
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        client.DefaultRequestHeaders.Add(header, ["one", "two"]);
        using var ambiguous = await client.PostAsJsonAsync(route, checkout);
        Assert.Equal(HttpStatusCode.BadRequest, ambiguous.StatusCode);
        Assert.Equal(0, calls);
        client.DefaultRequestHeaders.Remove(header);
        client.DefaultRequestHeaders.Add(header, "http-checkout");
        using var success = await client.PostAsJsonAsync(route, checkout);
        success.EnsureSuccessStatusCode();
        using var replay = await client.PostAsJsonAsync(route, checkout);
        replay.EnsureSuccessStatusCode();
        Assert.Equal(await success.Content.ReadFromJsonAsync<CheckoutSessionResponseDto>(),
            await replay.Content.ReadFromJsonAsync<CheckoutSessionResponseDto>());
        using var conflict = await client.PostAsJsonAsync(route, checkout with { PlanCode = "team" });
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.Equal(1, calls);
        Assert.Single(await billing.CheckoutIntents.ToListAsync());
    }
}
