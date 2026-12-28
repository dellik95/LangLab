using System.Text.Json;
using FluentValidation;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Application.Validation;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Identity.Application.Common.Abstractions;
using LangLab.Identity.Application.Common.Constants;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Application.Features.Register;

public sealed class RegisterUserRequestValidator : AbstractValidator<RegisterUserRequest>
{
    public RegisterUserRequestValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Email is required.")
            .EmailAddress().WithMessage("Email format is invalid.")
            .MaximumLength(ValidationLimits.EmailMaxLength);

        RuleFor(x => x.DisplayName)
            .NotEmpty().WithMessage("Display name is required.")
            .MaximumLength(ValidationLimits.DisplayNameMaxLength);

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("Password is required.")
            .MinimumLength(ValidationLimits.PasswordMinLength)
                .WithMessage($"Password must be at least {ValidationLimits.PasswordMinLength} characters long.")
            .MaximumLength(ValidationLimits.PasswordMaxLength)
            .Matches("[A-Za-z]").WithMessage("Password must contain at least one letter.")
            .Matches("[0-9]").WithMessage("Password must contain at least one digit.");

        RuleFor(x => x.AcceptedPrivacyVersion)
            .Equal(LegalDocumentVersions.CurrentPrivacyVersion)
            .WithMessage($"Current Privacy Policy version ({LegalDocumentVersions.CurrentPrivacyVersion}) must be accepted.");

        RuleFor(x => x.AcceptedTermsVersion)
            .Equal(LegalDocumentVersions.CurrentTermsVersion)
            .WithMessage($"Current Terms of Use version ({LegalDocumentVersions.CurrentTermsVersion}) must be accepted.");

        RuleFor(x => x.ConfirmedMinimumAge)
            .Equal(true)
            .WithMessage($"You must confirm you are at least {LegalDocumentVersions.MinimumConsentAgeEu} years old.");
    }
}
