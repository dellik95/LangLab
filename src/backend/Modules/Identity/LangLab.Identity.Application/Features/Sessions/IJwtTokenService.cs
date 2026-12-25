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

public interface IJwtTokenService
{
    IssuedAccessToken IssueAccessToken(User user, IReadOnlyList<string> roles, Guid? sessionFamilyId = null);
}
