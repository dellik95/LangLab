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

public interface IRegistrationRepository
{
    Task<bool> ExistsByNormalizedEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default);
    Task<bool> TryPersistNewUserAsync(User user, CancellationToken cancellationToken = default);
    Task<bool> TryPersistNewUserWithOutboxAsync(
        User user,
        SecurityToken verificationToken,
        string outboxType,
        string outboxPayloadJson,
        string dedupeKey,
        DateTimeOffset occurredAtUtc,
        CancellationToken cancellationToken = default);
}
