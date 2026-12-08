using System.Security.Cryptography;
using System.Text;

namespace LangLab.Content.Application.Offline;

internal static class OfflineSyncRules
{
    public static bool HasCourseLevelAccess(string levelCode, bool hasAllLevelsEntitlement) =>
        hasAllLevelsEntitlement || string.Equals(levelCode, "A1", StringComparison.OrdinalIgnoreCase) || string.Equals(levelCode, "A2", StringComparison.OrdinalIgnoreCase);

    public static string ComputeSha256(string text)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(text));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
