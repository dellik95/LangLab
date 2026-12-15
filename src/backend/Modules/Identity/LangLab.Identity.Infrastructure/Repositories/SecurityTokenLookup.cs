using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Identity.Infrastructure.Repositories;

internal static class SecurityTokenLookup
{
    internal static async Task<(SecurityToken Token, User User)?> FindAsync(IdentityDbContext db, string hash, CancellationToken ct)
    {
        var match = await (from token in db.SecurityTokens
                           join user in db.Users on token.UserId equals user.Id
                           where token.TokenHash == hash
                           select new { token, user }).SingleOrDefaultAsync(ct);
        return match == null ? null : (match.token, match.user);
    }
}
