using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Features.Learning.Vocabulary.Lookup;

public interface ILexemeLookupRepository
{
    Task<PublishedLookupLesson?> GetPublishedLessonAsync(Guid lessonId, LanguageCode language, CancellationToken cancellationToken);
    Task<Lexeme?> FindLexemeAsync(LanguageCode language, string normalizedTerm, string locale, Guid? lessonId, CancellationToken ct);
    Task<UserWord?> FindWordAsync(Guid userId, LanguageCode language, string normalizedTerm, string locale, CancellationToken ct);
}
