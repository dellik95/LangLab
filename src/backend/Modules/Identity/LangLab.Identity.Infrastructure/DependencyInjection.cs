using LangLab.Identity.Application.Security.ExternalLogins;
using LangLab.Identity.Application.Security.Mfa;
using System.Security.Claims;
using System.Text;
using LangLab.Identity.Contracts.Authorization;
using LangLab.Identity.Contracts.Privacy;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Identity.Application;
using LangLab.Identity.Application.Abstractions;
using LangLab.Identity.Application.AdminUsers;
using LangLab.Identity.Application.PasswordRecovery;
using LangLab.Identity.Application.Profile;
using LangLab.Identity.Application.Register;
using LangLab.Identity.Application.Reminders;
using LangLab.Identity.Application.Security;
using LangLab.Identity.Application.Sessions;
using LangLab.Identity.Application.SystemOps;
using LangLab.Identity.Application.Verification;
using LangLab.Identity.Contracts;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Domain.Enums;
using LangLab.Identity.Infrastructure.Email;
using LangLab.Identity.Infrastructure.Persistence;
using LangLab.Identity.Infrastructure.Repositories;
using LangLab.Identity.Infrastructure.Retention;
using LangLab.Identity.Infrastructure.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace LangLab.Identity.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddIdentityModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<LangLab.Identity.Application.Privacy.IPrivacyRequestRepository, LangLab.Identity.Infrastructure.Persistence.PrivacyRequestRepository>();
        services.AddScoped<LangLab.Identity.Contracts.IIdentityAnalyticsReader, LangLab.Identity.Infrastructure.Persistence.IdentityAnalyticsReader>();
        services.AddScoped<LangLab.Identity.Contracts.ICommunityProfileReader, LangLab.Identity.Infrastructure.Persistence.IdentityOperations>();
        services.AddScoped<LangLab.Identity.Contracts.IIdentityOperations, LangLab.Identity.Infrastructure.Persistence.IdentityOperations>();
        services.AddIdentityApplication();
        services.Configure<SmtpOptions>(configuration.GetSection(SmtpOptions.SectionName));
        services.Configure<PublicAppOptions>(configuration.GetSection(PublicAppOptions.SectionName));
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.Configure<GoogleOidcOptions>(configuration.GetSection(GoogleOidcOptions.SectionName));
        services.AddHttpClient("GoogleOidc");
        services.AddScoped<IGoogleOidcClient, GoogleOidcClient>();
        services.Configure<DataRetentionPolicyOptions>(configuration.GetSection(DataRetentionPolicyOptions.SectionName));
        var registrationPolicy = configuration.GetSection(RegistrationPolicy.SectionName).Get<RegistrationPolicy>()
            ?? new RegistrationPolicy();
        services.AddSingleton(registrationPolicy);

        var jwtOptions = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwtOptions.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwtOptions.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SigningKey)),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30)
                };

                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        var accessToken = context.Request.Query["access_token"];
                        var path = context.HttpContext.Request.Path;
                        if (!string.IsNullOrWhiteSpace(accessToken) &&
                            path.StartsWithSegments("/hubs", StringComparison.OrdinalIgnoreCase))
                        {
                            context.Token = accessToken;
                        }

                        return Task.CompletedTask;
                    },
                    OnTokenValidated = async context =>
                    {
                        var sub = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                        var credVerClaim = context.Principal?.FindFirstValue(JwtOptions.CredentialsVersionClaim);
                        if (!Guid.TryParse(sub, out var userId) || !int.TryParse(credVerClaim, out var tokenVersion))
                        {
                            context.Fail("Invalid token claims.");
                            return;
                        }

                        var db = context.HttpContext.RequestServices.GetRequiredService<IdentityDbContext>();
                        var state = await db.Users
                            .AsNoTracking()
                            .Where(u => u.Id == userId)
                            .Select(u => new { u.Status, u.CredentialsVersion })
                            .SingleOrDefaultAsync(context.HttpContext.RequestAborted);

                        if (state is null || state.Status != UserStatus.Active || state.CredentialsVersion != tokenVersion)
                        {
                            context.Fail("Token credentials version is no longer valid.");
                        }
                    }
                };
            });

        services.AddAuthorizationBuilder()
            .AddPolicy(AuthorizationPolicies.AuthenticatedUser, policy => policy.RequireAuthenticatedUser())
            .AddPolicy(AuthorizationPolicies.StudentOrAdmin, policy => policy.RequireRole(IdentityRoles.Student, IdentityRoles.Administrator))
            .AddPolicy(AuthorizationPolicies.AdminOnly, policy => policy.RequireRole(IdentityRoles.Administrator))
            .AddPolicy(AuthorizationPolicies.AdminConsoleAccess, policy => policy.RequireRole(IdentityRoles.AllStaffRoles))
            .AddPolicy(AuthorizationPolicies.ContentEdit, policy => policy.RequireRole(IdentityRoles.Administrator, IdentityRoles.Editor, IdentityRoles.Publisher))
            .AddPolicy(AuthorizationPolicies.ContentReview, policy => policy.RequireRole(IdentityRoles.Administrator, IdentityRoles.Reviewer, IdentityRoles.Publisher))
            .AddPolicy(AuthorizationPolicies.ContentPublish, policy => policy.RequireRole(IdentityRoles.Administrator, IdentityRoles.Publisher))
            .AddPolicy(AuthorizationPolicies.SupportRead, policy => policy.RequireRole(IdentityRoles.Administrator, IdentityRoles.Support));

        services.AddSingleton<IPasswordHasherService, AspNetPasswordHasherService>();
        services.AddSingleton<ICryptoTokenService, CryptoTokenService>();
        services.AddSingleton<IJwtTokenService, JwtTokenService>();
        services.AddScoped<IEmailSender, MailKitEmailSender>();
        services.AddScoped<IRegistrationRepository, RegistrationRepository>();
        services.AddScoped<IVerificationRepository, VerificationRepository>();
        services.AddScoped<ISessionRepository, SessionRepository>();
        services.AddScoped<IPasswordRecoveryRepository, PasswordRecoveryRepository>();
        services.AddScoped<IAdminUserRepository, AdminUserRepository>();
        services.AddScoped<IProfileRepository, ProfileRepository>();
        services.AddScoped<IRemindersRepository, RemindersRepository>();
        services.AddScoped<IMfaRepository, EfMfaSecurityRepository>();
        services.AddScoped<IExternalLoginRepository, EfMfaSecurityRepository>();
        services.AddScoped<ISystemOpsRepository, EfSystemOpsRepository>();
        services.AddScoped<IUserBillingPlanSync, UserBillingPlanSyncService>();
        services.AddScoped<IUserLearningContextReader, UserLearningContextReader>();
        services.AddScoped<IScopedAuthorizationService, ScopedAuthorizationService>();
        services.AddScoped<IEntitlementChecker, UserEntitlementChecker>();
        services.AddSingleton<RedisIdentityCache>();
        services.AddScoped<IUserSessionProfileReader, CachedUserSessionProfileReader>();
        services.AddScoped<IIdentityOutboxProcessor, IdentityOutboxProcessor>();
        services.AddScoped<IDataRetentionHandler, IdentityDataRetentionHandler>();
        services.AddScoped<DataRetentionCoordinator>();
        services.AddHostedService<IdentityOutboxBackgroundService>();
        services.AddHostedService<DataRetentionHostedService>();
        services.AddHostedService<DeletionRecoveryWorker>();

        var connectionString = LangLabDbContextExtensions.ResolveConnectionString(configuration);
        services.AddDbContext<IdentityDbContext>((sp, options) =>
            options.UseSqlServer(connectionString, sql =>
                sql.MigrationsHistoryTable(IdentitySchema.MigrationsHistoryTable, IdentitySchema.Name))
            .AddLangLabInterceptors(sp));

        return services;
    }
}
