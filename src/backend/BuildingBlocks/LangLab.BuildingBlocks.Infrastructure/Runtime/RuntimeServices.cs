using System.Security.Claims;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Infrastructure.Constants;
using Microsoft.AspNetCore.Http;

namespace LangLab.BuildingBlocks.Infrastructure.Runtime;

public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}

public sealed class HttpContextCurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => httpContextAccessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    public Guid? UserId
    {
        get
        {
            var raw = Principal?.FindFirstValue(ClaimTypes.NameIdentifier) ?? Principal?.FindFirstValue(ClaimTypeNames.Subject);
            return Guid.TryParse(raw, out var id) ? id : null;
        }
    }

    public string? Email => Principal?.FindFirstValue(ClaimTypes.Email) ?? Principal?.FindFirstValue(ClaimTypeNames.Email);

    public IReadOnlyCollection<string> Roles =>
        Principal?.FindAll(ClaimTypes.Role).Select(c => c.Value).Distinct(StringComparer.OrdinalIgnoreCase).ToArray()
        ?? [];

    public bool IsInRole(string role) =>
        Principal?.IsInRole(role) == true;
}

public sealed class ScopedUserSessionAccessor : IUserSessionAccessor, IUserSessionContextInitializer
{
    private UserSessionContext _current = UserSessionContext.AnonymousDefault;

    public UserSessionContext Current => _current;

    public void Initialize(UserSessionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _current = context;
    }
}
