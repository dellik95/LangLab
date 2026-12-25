using System.Text.Json;
using FluentValidation;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Application.Validation;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Identity.Application.Common.Abstractions;
using LangLab.Identity.Application.Common.Constants;
using LangLab.Identity.Application.Features.Register;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Application.Features.PasswordRecovery;

public interface IPasswordRecoveryRepository
{
    Task<User?> FindActiveUserByNormalizedEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default);
    Task<(SecurityToken Token, User User)?> FindResetTokenWithUserAsync(string tokenHash, CancellationToken cancellationToken = default);
    Task ReplaceResetTokenWithOutboxAsync(
        Guid userId,
        SecurityToken newToken,
        string outboxType,
        string outboxPayloadJson,
        string dedupeKey,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default);
    Task CompletePasswordResetAndRevokeSessionsAsync(
        User user,
        SecurityToken consumedToken,
        DateTimeOffset nowUtc,
        string traceId,
        CancellationToken cancellationToken = default);
}
