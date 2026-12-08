using LangLab.Ai.Domain.Constants;
using System.Text.Json;
using System.Text.RegularExpressions;
using LangLab.Ai.Application.Translation;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Infrastructure.Persistence;
using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Identity.Contracts;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;
using LangLab.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Api.Endpoints;

public static class TranslationAdministration
{
    public sealed record Search(string? Q, string? Source, string? Target, string? Provider, string? Type,
        string? ContentType, DateTimeOffset? From, DateTimeOffset? Until, string? Sort, int? Page);
    public sealed record Change(Guid Revision, string? Text, string? Provider);
    public sealed record StandardTranslation(string SourceLanguage, string TargetLanguage, string Text, string Translation,
        string InstructionLocale, string LevelCode);

    public static void MapTranslationAdministration(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/admin/ai/translations").RequireAuthorization(AuthorizationPolicies.AdminOnly).WithTags(ApiTags.AdminAi);
        group.AddEndpointFilter(async (ctx, next) =>
        {
            var http = ctx.HttpContext;
            http.Response.Headers.CacheControl = "private, no-store";
            if (!HttpMethods.IsGet(http.Request.Method) && http.Request.Path != "/api/admin/ai/translations/search")
            {
                var audit = http.RequestServices.GetRequiredService<IdentityDbContext>();
                audit.AuditEntries.Add(AuditEntry.Create(http.GetRequiredUserId(), null, AuditAction.TranslationAdministration,
                    null, JsonSerializer.Serialize(new { method = http.Request.Method, path = http.Request.Path.Value }),
                    ApiOutcomeMapper.ResolveTraceId(http), DateTimeOffset.UtcNow));
                await audit.SaveChangesAsync(http.RequestAborted);
            }
            try { return await next(ctx); }
            catch (DbUpdateConcurrencyException) { return Results.Conflict(); }
        });

        group.MapGet("/providers", (ITranslationStore store, CancellationToken ct) => store.GetProvidersAsync(ct));
        group.MapPut("/providers/{name}", async (string name, TranslationProviderSettings input, AiDbContext db, CancellationToken ct) =>
        {
            if (input.Name != name || !TranslationEndpoints.IsAllowed(name, input.Endpoint) || input.Priority is < 1 or > 100 || input.TimeoutSeconds is < 1 or > 120 ||
                input.RetryCount is < 0 or > 3 || input.MonthlyCharacterLimit < 0 || input.PricePerMillion is < 0 or > 100000 ||
                input.RequestsPerMinute < 0 || input.CircuitFailures is < 0 or > 100 || input.CircuitSeconds is < 1 or > 3600 ||
                input.Region is null || !Regex.IsMatch(input.Region, "^[a-z0-9-]{0,40}$") ||
                string.IsNullOrEmpty(input.Languages) || input.Languages.Length > 500 ||
                !input.Languages.Split(',').All(ContextualTranslatorHandler.IsLanguageCode)) return Results.BadRequest();
            var config = await db.Set<TranslationProviderSettings>().FindAsync([name], ct);
            if (config is null) return Results.NotFound();
            db.Entry(config).CurrentValues.SetValues(input);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });
        group.MapPost("/providers/{name}/test", async (string name, HttpContext http, ContextualTranslatorHandler handler, CancellationToken ct) =>
        {
            var request = new TranslateTextRequest("en", "es", "Good morning", "A1", "", "en", Guid.NewGuid().ToString("N"));
            var result = await handler.GenerateAsync(http.GetRequiredUserId(), request, ApiOutcomeMapper.ResolveTraceId(http), name, ct);
            return result.ToHttpResult(http, _ => Results.Ok(new { connected = true }));
        });
        group.MapGet("/usage", async (AiDbContext db, CancellationToken ct) =>
            await db.Set<TranslationAttempt>().GroupBy(x => new { x.Provider, x.Status }).Select(g => new {
                g.Key.Provider, g.Key.Status, requests = g.Count(), characters = g.Sum(x => (long)x.Characters),
                costUsd = g.Sum(x => x.CostUsd), latencyMs = g.Average(x => x.DurationMs) }).ToListAsync(ct));

        group.MapPost("/search", async (Search search, AiDbContext db, CancellationToken ct) =>
        {
            var (q, source, target, provider, type, contentType, from, until, sort, page) = search;
            var query = db.TranslationEntries.AsNoTracking().AsQueryable();
            if (!string.IsNullOrWhiteSpace(q)) query = query.Where(x => x.SourceText.Contains(q) || x.TranslatedText.Contains(q));
            if (source != null) query = query.Where(x => x.SourceLanguage == source);
            if (target != null) query = query.Where(x => x.TargetLanguage == target);
            if (provider != null) query = query.Where(x => x.Provider == provider);
            if (type == "standard") query = query.Where(x => x.UserId == Guid.Empty);
            if (type == "private") query = query.Where(x => x.UserId != Guid.Empty);
            if (contentType != null) query = query.Where(x => x.ContentType == contentType);
            if (from != null) query = query.Where(x => x.CreatedAtUtc >= from);
            if (until != null) query = query.Where(x => x.CreatedAtUtc < until);
            var count = await query.CountAsync(ct);
            var ordered = sort switch { "text" => query.OrderBy(x => x.SourceText), "oldest" => query.OrderBy(x => x.CreatedAtUtc),
                _ => query.OrderByDescending(x => x.CreatedAtUtc) };
            var items = await ordered.ThenBy(x => x.Id).Skip((Math.Clamp(page ?? 1, 1, 1000000) - 1) * 25).Take(25)
                .Select(x => new { x.Id, x.SourceText, x.TranslatedText, x.SourceLanguage, x.TargetLanguage,
                    x.Context, x.Provider, x.Model, x.LevelCode, x.InstructionLocale, x.Revision, x.IsManual,
                    x.CreatedAtUtc, x.UpdatedAtUtc, standard = x.UserId == Guid.Empty }).ToListAsync(ct);
            return Results.Ok(new { items, count });
        });
        group.MapPost("/standard", async (StandardTranslation input, ITranslationStore store, AiDbContext db, HttpContext http, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(input.Text) || input.Text.Length > AiLimits.TranslationTextMaxLength || string.IsNullOrWhiteSpace(input.Translation) ||
                input.Translation.Length > AiLimits.TranslationOutputMaxLength || !ContextualTranslatorHandler.IsLanguageCode(input.SourceLanguage) ||
                !ContextualTranslatorHandler.IsLanguageCode(input.TargetLanguage) || input.TargetLanguage == input.SourceLanguage || input.InstructionLocale is not ("uk" or "en") ||
                input.LevelCode is not ("A1" or "A2" or "B1" or "B2" or "C1" or "C2")) return Results.BadRequest();
            var text = input.Text.Trim().Normalize();
            var key = TranslationIdentity.Create(text, input.SourceLanguage, input.TargetLanguage, input.InstructionLocale, input.LevelCode, "");
            await using var lease = await store.LockAsync(Guid.Empty, key, ct);
            if (await store.FindAsync(Guid.Empty, key, ct) != null) return Results.Conflict();
            var now = DateTimeOffset.UtcNow;
            var entry = TranslationEntry.Create(Guid.Empty, Guid.NewGuid().ToString("N"), input.SourceLanguage, input.TargetLanguage,
                input.InstructionLocale, input.LevelCode, text, input.Translation, "{}", ApiOutcomeMapper.ResolveTraceId(http), now);
            entry.SetOrigin(key, "", "Manual", "", "");
            entry.Edit(input.Translation, now);
            db.Add(entry);
            await db.SaveChangesAsync(ct);
            return Results.Ok(new { entry.Id });
        });
        group.MapGet("/{id:guid}/history", async (Guid id, AiDbContext db, CancellationToken ct) =>
        {
            var json = await db.TranslationEntries.Where(x => x.Id == id).Select(x => x.ChangeHistoryJson).FirstOrDefaultAsync(ct);
            return json is null ? Results.NotFound() : Results.Content(json, "application/json");
        });
        group.MapPost("/{id:guid}/{action}", async (Guid id, string action, Change change, HttpContext http, AiDbContext db,
            ITranslationStore store, ContextualTranslatorHandler handler, CancellationToken ct) =>
        {
            var identity = await db.TranslationEntries.Where(x => x.Id == id).Select(x => new { x.UserId, x.IdentityKey }).SingleOrDefaultAsync(ct);
            if (identity is null) return Results.NotFound();
            await using var lease = await store.LockAsync(identity.UserId, identity.IdentityKey ?? id.ToString(), ct);
            var entry = await db.TranslationEntries.SingleOrDefaultAsync(x => x.Id == id, ct);
            if (entry is null) return Results.NotFound();
            if (entry.Revision != change.Revision) return Results.Conflict();
            var actor = http.GetRequiredUserId();
            var now = DateTimeOffset.UtcNow;
            switch (action)
            {
                case "edit" when !string.IsNullOrWhiteSpace(change.Text) && change.Text.Length <= AiLimits.TranslationOutputMaxLength:
                    entry.RecordRevision(actor, now);
                    entry.Edit(change.Text, now);
                    break;
                case "regenerate" when entry.IdentityKey != null:
                    var request = new TranslateTextRequest(entry.SourceLanguage, entry.TargetLanguage, entry.SourceText, entry.LevelCode,
                        entry.Context, entry.InstructionLocale, Guid.NewGuid().ToString("N"));
                    var outcome = await handler.GenerateAsync(actor, request, ApiOutcomeMapper.ResolveTraceId(http), change.Provider, ct);
                    if (outcome.Value is DomainFailure failure) return failure.ToProblemResult(http);
                    entry.RecordRevision(actor, now);
                    entry.Replace((TranslationEntry)outcome.Value!, now);
                    break;
                case "invalidate":
                    db.Remove(entry);
                    break;
                default: return Results.BadRequest();
            }
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });
    }
}
