using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using EmailAddress = LangLab.BuildingBlocks.Domain.ValueObjects.Email;
using LangLab.Identity.Application.Common.Abstractions;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;
using LangLab.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Identity.Infrastructure.Bootstrap;

public enum BootstrapAdminStatus
{
    Created = 0,
    SkippedAlreadyExists = 1
}
public sealed record BootstrapAdminInput(string Email, string Password, string DisplayName);
