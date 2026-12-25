namespace LangLab.Content.Application.Features.Curriculum.Import;

public sealed class ImportConflictException(Exception inner) : Exception("Concurrent catalog change.", inner);
