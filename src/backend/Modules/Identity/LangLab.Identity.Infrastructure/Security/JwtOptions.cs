using LangLab.Identity.Contracts;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Identity.Application.Common.Constants;
using LangLab.Identity.Application.Features.Sessions;
using LangLab.Identity.Domain.Entities;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace LangLab.Identity.Infrastructure.Security;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";
    public const string CredentialsVersionClaim = "cred_ver";
    public const string ScopedRoleClaim = "role_scope";
    public const string DefaultDevSigningKey = "LangLab_Local_Development_Signing_Key_Must_Be_At_Least_32_Bytes_Long!";

    public string Issuer { get; init; } = "https://api.langlab.local";
    public string Audience { get; init; } = "langlab-web";
    public string SigningKey { get; init; } = DefaultDevSigningKey;
    public int AccessTokenMinutes { get; init; } = IdentityApplicationConstants.AccessTokenDefaultMinutes;
    public int RefreshTokenDays { get; init; } = IdentityApplicationConstants.RefreshTokenDefaultDays;
}
