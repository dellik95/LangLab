using FluentValidation;
using LangLab.Identity.Application.Features.AdminUsers;
using LangLab.Identity.Application.Features.PasswordRecovery;
using LangLab.Identity.Application.Features.Profile;
using LangLab.Identity.Application.Features.Register;
using LangLab.Identity.Application.Features.Security.ExternalLogins;
using LangLab.Identity.Application.Features.Security.Mfa;
using LangLab.Identity.Application.Features.Sessions;
using LangLab.Identity.Application.Features.SystemOps;
using LangLab.Identity.Application.Features.Verification;
using Microsoft.Extensions.DependencyInjection;

namespace LangLab.Identity.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddIdentityApplication(this IServiceCollection services)
    {
        services.AddScoped<LangLab.Identity.Application.Features.Privacy.PrivacyDataRequestService>();
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);
        services.AddScoped<RegisterUserHandler>();
        services.AddScoped<VerifyEmailHandler>();
        services.AddScoped<ResendVerificationHandler>();
        services.AddScoped<LoginHandler>();
        services.AddScoped<RefreshSessionHandler>();
        services.AddScoped<LogoutHandler>();
        services.AddScoped<GetCurrentUserHandler>();
        services.AddScoped<ListMySessionsQueryHandler>();
        services.AddScoped<RevokeSessionCommandHandler>();
        services.AddScoped<RevokeAllSessionsCommandHandler>();
        services.AddScoped<ForgotPasswordHandler>();
        services.AddScoped<ResetPasswordHandler>();
        services.AddScoped<SearchAdminUsersQueryHandler>();
        services.AddScoped<UpdateAdminUserCommandHandler>();
        services.AddScoped<ViewAndAuditAdminUserCommandHandler>();
        services.AddScoped<RevokeUserSessionsCommandHandler>();
        services.AddScoped<SearchAuditLogsQueryHandler>();
        services.AddScoped<GetRolesOverviewQueryHandler>();
        services.AddScoped<GrantScopedRoleCommandHandler>();
        services.AddScoped<RevokeScopedRoleCommandHandler>();
        services.AddScoped<GetProfileQueryHandler>();
        services.AddScoped<UpdateProfileCommandHandler>();
        services.AddScoped<UpdateUiLocaleCommandHandler>();
        services.AddScoped<TryCreateChallengeIfMfaEnabledCommandHandler>();
        services.AddScoped<GetMfaStatusQueryHandler>();
        services.AddScoped<BeginMfaEnrollmentCommandHandler>();
        services.AddScoped<ConfirmMfaEnrollmentCommandHandler>();
        services.AddScoped<DisableMfaCommandHandler>();
        services.AddScoped<VerifyMfaLoginCommandHandler>();
        services.AddScoped<GetProvidersStatusQueryHandler>();
        services.AddScoped<FindOidcStateQueryHandler>();
        services.AddScoped<CompleteExternalLoginCommandHandler>();
        services.AddScoped<ListExternalLoginsQueryHandler>();
        services.AddScoped<StartExternalOidcCommandHandler>();
        services.AddScoped<CompleteExternalLinkCallbackCommandHandler>();
        services.AddScoped<UnlinkExternalLoginCommandHandler>();
        services.AddScoped<IMfaChallengeIssuer>(sp => sp.GetRequiredService<TryCreateChallengeIfMfaEnabledCommandHandler>());
        services.AddScoped<ListSettingsCommandHandler>();
        services.AddScoped<UpdateSettingCommandHandler>();
        services.AddScoped<ListFeatureFlagsCommandHandler>();
        services.AddScoped<UpdateFeatureFlagCommandHandler>();
        services.AddScoped<ListSystemJobsCommandHandler>();
        services.AddScoped<RetryJobCommandHandler>();
        return services;
    }
}
