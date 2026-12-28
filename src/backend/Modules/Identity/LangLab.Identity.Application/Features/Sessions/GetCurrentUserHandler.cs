using FluentValidation;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Application.Validation;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Identity.Application.Common.Abstractions;
using LangLab.Identity.Application.Common.Constants;
using LangLab.Identity.Application.Features.Security.Mfa;
using LangLab.Identity.Contracts;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Application.Features.Sessions;

public sealed class GetCurrentUserHandler(ISessionRepository repository, IClock clock)
{
    public async Task<Outcome<AuthenticatedUserDto>> HandleAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await repository.FindUserWithAuthDataByIdAsync(userId, cancellationToken);
        if (user is null || user.Status != UserStatus.Active)
        {
            return (DomainFailure)new UnauthorizedFailure(IdentityErrorCodes.InvalidCredentials, "User session is no longer valid.");
        }

        var roles = LoginHandler.ExtractRoles(user);
        return LoginHandler.BuildUserDto(user, roles, clock.UtcNow);
    }
}
