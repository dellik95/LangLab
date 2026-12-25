using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Features.Curriculum.Import;

public sealed class ContentImportPlan(IContentImportRepository repository, DateTimeOffset now)
{
    private readonly List<ImportDecision> decisions = [];
    private readonly List<Func<CancellationToken, Task>> changes = [];
    private readonly List<(CourseModule Module, int Temporary, int Final)> moves = [];

    public HashSet<Guid> ImageIds { get; } = [];
    public List<ImportLesson> Lessons { get; } = [];

    public void Decide(string key, ImportAction action) => decisions.Add(new(key, action));
    public void Add(Func<CancellationToken, Task> change) => changes.Add(change);
    public void Move(CourseModule module, int temporary, int final) => moves.Add((module, temporary, final));

    public void Localize(string type, Guid id, IReadOnlyDictionary<string, LocalizedMetadataInput>? texts) =>
        Add(ct => SyncLocalizationsAsync(type, id, texts, now, ct));

    public ImportSummaryReport Report(string source, string language, bool dryRun)
    {
        int Count(ImportAction action) => decisions.Count(d => d.Action == action);
        var warnings = decisions.Where(d => d.Action == ImportAction.Conflict)
            .Select(d => $"Preserved manual edits for '{d.SourceKey}'.").ToArray();
        return new(source, language, dryRun, Count(ImportAction.CreateCourse), Count(ImportAction.CreateModule),
            Count(ImportAction.CreateLesson), Count(ImportAction.UpdateLesson), Count(ImportAction.SkipLesson), warnings.Length, warnings, [])
            { Decisions = decisions };
    }

    public async Task ApplyAsync(CancellationToken ct)
    {
        // Vacate occupied positions before inserting modules at those same positions.
        if (moves.Count > 0)
        {
            foreach (var move in moves) move.Module.SetPosition(move.Temporary);
            await repository.SaveChangesAsync(ct);
            foreach (var move in moves) move.Module.SetPosition(move.Final);
        }
        foreach (var change in changes)
        {
            ct.ThrowIfCancellationRequested();
            await change(ct);
        }
        await repository.SaveChangesAsync(ct);
    }

    private async Task SyncLocalizationsAsync(
        string entityType,
        Guid entityId,
        IReadOnlyDictionary<string, LocalizedMetadataInput>? localizations,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (localizations is null || localizations.Count == 0)
        {
            return;
        }

        foreach (var (locale, meta) in localizations)
        {
            if (string.IsNullOrWhiteSpace(locale))
            {
                continue;
            }

            if (!string.IsNullOrWhiteSpace(meta.Title))
            {
                await repository.UpsertLocalizedTextAsync(entityType, entityId, "title", locale, meta.Title, now, cancellationToken);
            }

            if (!string.IsNullOrWhiteSpace(meta.Summary))
            {
                await repository.UpsertLocalizedTextAsync(entityType, entityId, "summary", locale, meta.Summary, now, cancellationToken);
            }

            if (!string.IsNullOrWhiteSpace(meta.Program) && string.Equals(entityType, "Course", StringComparison.OrdinalIgnoreCase))
            {
                await repository.UpsertLocalizedTextAsync(entityType, entityId, "program", locale, meta.Program, now, cancellationToken);
            }
        }
    }
}
