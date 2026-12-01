using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Identity.Application;
using LangLab.Identity.Application.Abstractions;
using LangLab.Identity.Application.Register;
using LangLab.Identity.Application.Verification;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Infrastructure.Email;
using LangLab.Identity.Infrastructure.Persistence;
using LangLab.Identity.Infrastructure.Repositories;
using LangLab.Identity.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LangLab.Identity.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddIdentityModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddIdentityApplication();
        services.Configure<SmtpOptions>(configuration.GetSection(SmtpOptions.SectionName));
        services.Configure<PublicAppOptions>(configuration.GetSection(PublicAppOptions.SectionName));
        services.AddSingleton<IPasswordHasherService, AspNetPasswordHasherService>();
        services.AddSingleton<ICryptoTokenService, CryptoTokenService>();
        services.AddScoped<IEmailSender, MailKitEmailSender>();
        services.AddScoped<IRegistrationRepository, RegistrationRepository>();
        services.AddScoped<IVerificationRepository, VerificationRepository>();
        services.AddScoped<IIdentityOutboxProcessor, IdentityOutboxProcessor>();
        services.AddHostedService<IdentityOutboxBackgroundService>();

        var connectionString = configuration.GetConnectionString(DatabaseConfiguration.DefaultConnectionName);

        services.AddDbContext<IdentityDbContext>((sp, options) =>
        {
            if (!string.IsNullOrWhiteSpace(connectionString))
            {
                options.UseSqlServer(connectionString, sql =>
                    sql.MigrationsHistoryTable(IdentitySchema.MigrationsHistoryTable, IdentitySchema.Name));
            }
            else
            {
                options.UseSqlServer(DatabaseConfiguration.DesignTimeConnectionString, sql =>
                    sql.MigrationsHistoryTable(IdentitySchema.MigrationsHistoryTable, IdentitySchema.Name));
            }

            options.AddInterceptors(
                sp.GetRequiredService<AuditingSaveChangesInterceptor>(),
                sp.GetRequiredService<SoftDeleteSaveChangesInterceptor>(),
                sp.GetRequiredService<DomainEventsAndOutboxInterceptor>(),
                sp.GetRequiredService<SlowQueryDbCommandInterceptor>());
        });

        return services;
    }
}
