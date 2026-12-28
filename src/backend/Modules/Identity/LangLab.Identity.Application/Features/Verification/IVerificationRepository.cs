using System.Text.Json;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Identity.Application.Common.Abstractions;
using LangLab.Identity.Application.Common.Constants;
using LangLab.Identity.Application.Features.Register;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Application.Features.Verification;

public interface IVerificationRepository
{
    Task<(SecurityToken Token, User User)?> FindVerificationTokenWithUserAsync(string tokenHash, CancellationToken cancellationToken = default);
    Task<User?> FindPendingUserByNormalizedEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default);
    Task SaveVerificationAsync(CancellationToken cancellationToken = default);
    Task ReplaceVerificationTokenWithOutboxAsync(
        Guid userId,
        SecurityToken newToken,
        string outboxType,
        string outboxPayloadJson,
        string dedupeKey,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default);
}
