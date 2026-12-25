using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Identity.Contracts.Privacy;
using LangLab.Identity.Application.Common.Abstractions;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;

namespace LangLab.Identity.Application.Features.Privacy;

public enum PrivacyResultKind { Completed, Created, Missing, Invalid, Expired, Forbidden, Accepted }
public sealed record CreateDataRequestInput(
    DataRequestType Type,
    string? CurrentPassword = null);
public sealed record DataRequestDto(
    Guid Id,
    string Type,
    string Status,
    DateTimeOffset ExpiresAtUtc,
    DateTimeOffset? CompletedAtUtc,
    DateTimeOffset CreatedAtUtc,
    string? DownloadUrl,
    bool IsExpired);
public sealed record DataRequestDownloadResult(
    PrivacyResultKind Kind,
    string? PayloadJson = null,
    string? FileName = null,
    string? ErrorMessage = null);
