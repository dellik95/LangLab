using System.Text.Json;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.Identity.Application.Common.Abstractions;
using LangLab.Identity.Application.Common.Constants;
using LangLab.Identity.Application.Features.Register;
using LangLab.Identity.Infrastructure.Persistence;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace LangLab.Identity.Infrastructure.Email;

public static class IdentityEmailTemplates
{
    private const string VerifyPath = "/auth/verify-email";
    private const string ResetPath = "/auth/reset-password";
    private const string DisplayNameParam = "displayName";
    private const string DisplayNameHtmlParam = "displayNameHtml";
    private const string LinkParam = "link";
    private const string ExpiryHoursParam = "expiryHours";

    public static TransactionalEmailMessage BuildActivationEmail(
        ActivationEmailOutboxPayload payload,
        string publicBaseUrl,
        ILocalizationService localization)
    {
        var link = $"{publicBaseUrl.TrimEnd('/')}{VerifyPath}?token={Uri.EscapeDataString(payload.RawToken)}";
        var parameters = new Dictionary<string, object?>
        {
            [DisplayNameParam] = payload.DisplayName,
            [DisplayNameHtmlParam] = System.Net.WebUtility.HtmlEncode(payload.DisplayName),
            [LinkParam] = link,
            [ExpiryHoursParam] = IdentityApplicationConstants.VerificationTokenExpiryHours
        };

        return new TransactionalEmailMessage(
            payload.Email,
            localization.GetString(LocalizationKeys.EmailActivationSubject, payload.UiLocale, parameters),
            localization.GetString(LocalizationKeys.EmailActivationHtmlBody, payload.UiLocale, parameters),
            localization.GetString(LocalizationKeys.EmailActivationTextBody, payload.UiLocale, parameters));
    }

    public static TransactionalEmailMessage BuildPasswordResetEmail(
        PasswordResetEmailOutboxPayload payload,
        string publicBaseUrl,
        ILocalizationService localization)
    {
        var link = $"{publicBaseUrl.TrimEnd('/')}{ResetPath}?token={Uri.EscapeDataString(payload.RawToken)}";
        var parameters = new Dictionary<string, object?>
        {
            [DisplayNameParam] = payload.DisplayName,
            [DisplayNameHtmlParam] = System.Net.WebUtility.HtmlEncode(payload.DisplayName),
            [LinkParam] = link,
            [ExpiryHoursParam] = IdentityApplicationConstants.PasswordResetTokenExpiryHours
        };

        return new TransactionalEmailMessage(
            payload.Email,
            localization.GetString(LocalizationKeys.EmailPasswordResetSubject, payload.UiLocale, parameters),
            localization.GetString(LocalizationKeys.EmailPasswordResetHtmlBody, payload.UiLocale, parameters),
            localization.GetString(LocalizationKeys.EmailPasswordResetTextBody, payload.UiLocale, parameters));
    }
}
