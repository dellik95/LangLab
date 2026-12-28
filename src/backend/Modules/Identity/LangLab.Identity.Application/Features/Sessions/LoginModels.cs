using LangLab.BuildingBlocks.Application.Validation;
using LangLab.Identity.Application.Features.Security.Mfa;
using FluentValidation;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Identity.Application.Common.Abstractions;
using LangLab.Identity.Application.Common.Constants;
using LangLab.Identity.Contracts;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Application.Features.Sessions;

public sealed record LoginRequest(string Email, string Password, bool RememberMe = false);
public sealed record AuthenticatedUserDto(
    Guid Id,
    string Email,
    string DisplayName,
    IReadOnlyList<string> Roles,
    string UiLocale,
    string ActiveTargetLanguage,
    bool OnboardingCompleted,
    string PlanCode = PlanCodes.Free,
    IReadOnlyDictionary<string, bool>? Entitlements = null,
    IReadOnlyList<ScopedRoleAssignmentDto>? ScopedRoles = null);
public sealed record AuthTokenPair(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAtUtc,
    string RawRefreshToken,
    DateTimeOffset RefreshTokenExpiresAtUtc,
    AuthenticatedUserDto User,
    bool MfaRequired = false,
    string? MfaChallengeToken = null);
public sealed record AuthSessionResponse(
    string AccessToken,
    DateTimeOffset ExpiresAtUtc,
    AuthenticatedUserDto User,
    bool MfaRequired = false,
    string? MfaChallengeToken = null);
public sealed record IssuedAccessToken(string Token, DateTimeOffset ExpiresAtUtc);
