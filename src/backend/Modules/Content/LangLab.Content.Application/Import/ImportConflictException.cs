namespace LangLab.Content.Application.Import;

public sealed class ImportConflictException(Exception inner) : Exception("Concurrent catalog change.", inner);
