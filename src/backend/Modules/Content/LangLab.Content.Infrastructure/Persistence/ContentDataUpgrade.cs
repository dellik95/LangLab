namespace LangLab.Content.Infrastructure.Persistence;

/// <summary>Idempotent data upgrade hook for the Content module.</summary>
public static class ContentDataUpgrade
{
    public static Task ApplyAsync(ContentDbContext db, CancellationToken ct = default) => Task.CompletedTask;
}
