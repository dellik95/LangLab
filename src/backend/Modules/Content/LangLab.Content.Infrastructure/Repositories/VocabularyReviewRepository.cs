using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Content.Application.Features.Learning.Vocabulary.Reviews;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Content.Infrastructure.Repositories;

public sealed class VocabularyReviewRepository(ContentDbContext dbContext) : IVocabularyReviewRepository
{
    public Task<IReadOnlyList<UserWord>> GetUserWordsAsync(
        Guid userId,
        LanguageCode targetLanguage,
        string locale,
        CancellationToken cancellationToken = default) =>
        VocabularyQueries.GetUserWordsAsync(dbContext, userId, targetLanguage, locale, cancellationToken);

    public Task<UserWord?> FindUserWordByIdAsync(Guid userWordId, CancellationToken cancellationToken = default) =>
        VocabularyQueries.FindUserWordByIdAsync(dbContext, userWordId, cancellationToken);

    public Task<WordReviewEvent?> FindReviewEventByRequestIdAsync(
        Guid userId,
        string requestId,
        CancellationToken cancellationToken = default) =>
        dbContext.WordReviewEvents
            .AsNoTracking()
            .SingleOrDefaultAsync(e => e.UserId == userId && e.RequestId == requestId, cancellationToken);

    public Task AddReviewEventAsync(WordReviewEvent reviewEvent, CancellationToken cancellationToken = default)
    {
        dbContext.WordReviewEvents.Add(reviewEvent);
        return Task.CompletedTask;
    }

    public async Task<bool> TrySaveReviewAsync(CancellationToken ct)
    {
        try
        {
            await dbContext.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateConcurrencyException) { }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException sql && SqlServerErrors.IsUniqueViolation(sql.Number)
            && ex.Entries.Any(e => e.Entity is WordReviewEvent or UserWordReviewState or UserMistake)) { }

        dbContext.ChangeTracker.Clear();
        return false;
    }
}
