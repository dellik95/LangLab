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

public interface ISessionRepository
{
    Task<User?> FindUserWithAuthDataByEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default);
    Task<User?> FindUserWithAuthDataByIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<RefreshSession?> FindRefreshSessionByTokenHashAsync(string tokenHash, CancellationToken cancellationToken = default);
    Task<RefreshSession?> FindSessionByIdAsync(Guid sessionId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RefreshSession>> FindSessionsByFamilyIdAsync(Guid familyId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RefreshSession>> FindActiveSessionsByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task AddRefreshSessionAsync(RefreshSession session, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
