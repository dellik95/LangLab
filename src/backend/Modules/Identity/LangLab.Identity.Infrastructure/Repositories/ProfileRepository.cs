using LangLab.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using LangLab.Identity.Application.Features.Profile;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Identity.Infrastructure.Repositories;

public sealed class ProfileRepository(IdentityDbContext dbContext) : IProfileRepository
{
    public Task<User?> FindUserWithProfilesAsync(Guid userId, CancellationToken cancellationToken = default) =>
        dbContext.Users
            .Include(u => u.Profile)
            .Include(u => u.LanguageProfiles)
            .SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);

    public Task AddLanguageProfileAsync(UserLanguageProfile languageProfile, CancellationToken cancellationToken = default)
    {
        dbContext.UserLanguageProfiles.Add(languageProfile);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesAsync(cancellationToken);

    public async Task<bool> TrySaveProfileAsync(CancellationToken cancellationToken)
    {
        try
        {
            await SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException ||
            ex.InnerException is SqlException sql && SqlServerErrors.IsUniqueViolation(sql.Number)
            && ex.Entries.Any(e => e.Entity is UserLanguageProfile))
        {
            dbContext.ChangeTracker.Clear();
            return false;
        }
    }
}
