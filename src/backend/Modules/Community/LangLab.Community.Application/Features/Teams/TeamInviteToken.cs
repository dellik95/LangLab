using System.Security.Cryptography;
using System.Text;

namespace LangLab.Community.Application.Features.Teams;

internal static class TeamInviteToken
{
    public static string HashToken(string rawToken)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
