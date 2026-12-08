using LangLab.Identity.Application.Security.ExternalLogins;
using LangLab.Identity.Application.Security.Mfa;
using FluentValidation;
using LangLab.Identity.Application.AdminUsers;
using LangLab.Identity.Application.PasswordRecovery;
using LangLab.Identity.Application.Profile;
using LangLab.Identity.Application.Register;
using LangLab.Identity.Application.Reminders;
using LangLab.Identity.Application.Security;
using LangLab.Identity.Application.Sessions;
using LangLab.Identity.Application.SystemOps;
using LangLab.Identity.Application.Verification;
using Microsoft.Extensions.DependencyInjection;

namespace LangLab.Identity.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddIdentityApplication(this IServiceCollection services)
    {
        services.AddScoped<LangLab.Identity.Application.Privacy.PrivacyDataRequestService>();
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);
        services.AddScoped<RegisterUserHandler>();
        services.AddScoped<VerifyEmailHandler>();
        services.AddScoped<ResendVerificationHandler>();
        services.AddScoped<LoginHandler>();
        services.AddScoped<RefreshSessionHandler>();
        services.AddScoped<LogoutHandler>();
        services.AddScoped<GetCurrentUserHandler>();
        services.AddScoped<UserSessionsHandler>();
        services.AddScoped<ForgotPasswordHandler>();
        services.AddScoped<ResetPasswordHandler>();
        services.AddScoped<AdminUsersHandler>();
        services.AddScoped<ProfileHandler>();
        services.AddScoped<RemindersHandler>();
        services.AddScoped<MfaHandler>();
        services.AddScoped<ExternalLoginHandler>();
        services.AddScoped<IMfaChallengeIssuer>(sp => sp.GetRequiredService<MfaHandler>());
        services.AddScoped<SystemOpsHandler>();
        return services;
    }
}
