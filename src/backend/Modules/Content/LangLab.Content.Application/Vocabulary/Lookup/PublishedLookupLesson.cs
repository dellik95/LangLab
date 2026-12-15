using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Vocabulary.Lookup;

public sealed record PublishedLookupLesson(Lesson Lesson, string InstructionLocale, string LevelCode);
