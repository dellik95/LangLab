using System.Security.Cryptography;
using System.Text;
using LangLab.Content.Domain.Constants;

namespace LangLab.Content.Application.Features.Learning.Offline;

internal static class OfflineSyncRules
{
    public static bool HasCourseLevelAccess(string levelCode, bool hasAllLevelsEntitlement) =>
        hasAllLevelsEntitlement || CourseAccess.IsFreeLevel(levelCode);

    public static string ComputeSha256(string text)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(text));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
