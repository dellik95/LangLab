using LangLab.BuildingBlocks.Application.Configuration;
using LangLab.BuildingBlocks.Infrastructure.Caching;
using Microsoft.Extensions.Options;
using LangLab.Identity.Application.Features.Security.ExternalLogins;
using LangLab.Identity.Application.Features.Security.Mfa;
using System.Security.Claims;
using System.Text;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Identity.Contracts.Privacy;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Identity.Application;
using LangLab.Identity.Application.Common.Abstractions;
using LangLab.Identity.Application.Features.AdminUsers;
using LangLab.Identity.Application.Features.PasswordRecovery;
using LangLab.Identity.Application.Features.Profile;
using LangLab.Identity.Application.Features.Register;
using LangLab.Identity.Application.Features.Security;
using LangLab.Identity.Application.Features.Sessions;
using LangLab.Identity.Application.Features.SystemOps;
using LangLab.Identity.Application.Features.Verification;
using LangLab.Identity.Contracts;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Domain.Enums;
using LangLab.Identity.Infrastructure.Email;
using LangLab.Identity.Infrastructure.Health;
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
        services.AddScoped<LangLab.Identity.Application.Features.Privacy.IPrivacyRequestRepository, LangLab.Identity.Infrastructure.Persistence.PrivacyRequestRepository>();
        services.AddScoped<LangLab.Identity.Contracts.IIdentityAnalyticsReader, LangLab.Identity.Infrastructure.Persistence.IdentityAnalyticsReader>();
        services.AddScoped<LangLab.Identity.Contracts.ICommunityProfileReader, LangLab.Identity.Infrastructure.Persistence.IdentityOperations>();
        services.AddScoped<LangLab.Identity.Contracts.INotificationRecipientReader, LangLab.Identity.Infrastructure.Persistence.NotificationRecipientReader>();
        services.AddScoped<LangLab.Identity.Contracts.IIdentityOperations, LangLab.Identity.Infrastructure.Persistence.IdentityOperations>();
        services.AddIdentityApplication();
        services.AddOptionsWithValidateOnStart<SmtpOptions, ValidateSmtpOptions>()
            .Bind(configuration.GetSection(SmtpOptions.SectionName))
            .Configure(o => o.Configured = configuration.GetSection(SmtpOptions.SectionName).Exists());
        services.AddOptionsWithValidateOnStart<PublicAppOptions, ValidatePublicAppOptions>()
            .Bind(configuration.GetSection(PublicAppOptions.SectionName));
        services.AddOptionsWithValidateOnStart<JwtOptions, ValidateJwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName));
        services.AddOptionsWithValidateOnStart<GoogleOidcOptions, ValidateGoogleOidcOptions>()
            .Bind(configuration.GetSection(GoogleOidcOptions.SectionName));
        services.AddHttpClient("GoogleOidc");
        services.AddScoped<IGoogleOidcClient, GoogleOidcClient>();
        services.AddOptionsWithValidateOnStart<DataRetentionPolicyOptions, ValidateDataRetentionPolicyOptions>()
            .Bind(configuration.GetSection(DataRetentionPolicyOptions.SectionName));
        services.AddOptions<EditableSettingsOptions>().Bind(configuration.GetSection(EditableSettingsOptions.SectionName));
        services.AddSingleton(sp => sp.GetRequiredService<IOptions<EditableSettingsOptions>>().Value);
        services.AddOptions<RegistrationPolicy>().Bind(configuration.GetSection(RegistrationPolicy.SectionName));
        services.AddSingleton(sp => sp.GetRequiredService<IOptions<RegistrationPolicy>>().Value);

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((options, settings) =>
            {
                var jwtOptions = settings.Value;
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
            .AddPolicy(AuthorizationPolicies.ContentEdit, policy => policy.RequireRole(IdentityRoles.ContentEditors))
            .AddPolicy(AuthorizationPolicies.ContentReview, policy => policy.RequireRole(IdentityRoles.ContentReviewers))
            .AddPolicy(AuthorizationPolicies.ContentPublish, policy => policy.RequireRole(IdentityRoles.ContentPublishers))
            .AddPolicy(AuthorizationPolicies.SupportRead, policy => policy.RequireRole(IdentityRoles.SupportReaders));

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
        services.AddScoped<IMfaRepository, MfaSecurityRepository>();
        services.AddScoped<IExternalLoginRepository, MfaSecurityRepository>();
        services.AddScoped<ISystemOpsRepository, SystemOpsRepository>();
        services.AddScoped<IUserBillingPlanSync, UserBillingPlanSyncService>();
        services.AddScoped<IUserLearningContextReader, UserLearningContextReader>();
        services.AddScoped<IScopedAuthorizationService, ScopedAuthorizationService>();
        services.AddScoped<IEntitlementChecker, UserEntitlementChecker>();
        services.AddOptionsWithValidateOnStart<IdentityCacheOptions, ValidateRedisGenerationOptions<IdentityCacheOptions>>()
            .Bind(configuration.GetSection(IdentityCacheOptions.SectionName))
            .Configure(o => o.ConnectionString = configuration.GetConnectionString("Redis"));
        services.AddSingleton<RedisIdentityCache>();
        services.AddScoped<IUserSessionProfileReader, CachedUserSessionProfileReader>();
        services.AddScoped<IIdentityOutboxProcessor, IdentityOutboxProcessor>();
        services.AddScoped<IDataRetentionHandler, IdentityDataRetentionHandler>();
        services.AddScoped<DataRetentionCoordinator>();
        services.AddScoped<IModuleDependencyHealthProbe, IdentityDependencyHealthProbe>();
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
