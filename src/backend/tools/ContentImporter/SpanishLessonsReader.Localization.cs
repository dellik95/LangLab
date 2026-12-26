using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Content.Application.Features.Curriculum.Import;

namespace LangLab.ContentImporter;

public sealed partial class SpanishLessonsReader
{
    private async Task<IReadOnlyDictionary<string, HandbookLocalizedDocument>?> LoadLocalizedUnitOverlaysAsync(
        Dictionary<string, string>? localizedFiles,
        CatalogUnitEntry entry,
        string unitsDir,
        UnitDetailDocument original,
        CancellationToken cancellationToken)
    {
        if (localizedFiles is null || localizedFiles.Count == 0)
        {
            return null;
        }

        var result = new Dictionary<string, HandbookLocalizedDocument>(StringComparer.OrdinalIgnoreCase);
        foreach (var (rawLocale, rawFile) in localizedFiles)
        {
            var locale = rawLocale?.Trim().ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(locale) || string.IsNullOrWhiteSpace(rawFile))
            {
                continue;
            }

            var path = ResolveRequiredFile(unitsDir, rawFile, $"courses.json $.localizedFiles.{locale}");
            var unitData = await ReadUnitAsync(path, unitsDir, cancellationToken);
            ValidateTranslation(original, unitData, path);
            result[locale] = BuildLocalizedUnitParts(entry, unitData, [], []);
        }

        return result.Count > 0 ? result : null;
    }

    private static HandbookLocalizedDocument BuildLocalizedUnitParts(
        CatalogUnitEntry entry,
        UnitDetailDocument unitData,
        List<string> theoryFallback,
        List<string> examplesFallback)
    {
        var sections = new List<HandbookSection>();
        var allExamples = new List<HandbookExample>();

        var letters = (unitData.Letters ?? [])
            .Where(l => !string.IsNullOrWhiteSpace(l.Letter))
            .Select(l => new HandbookAlphabetLetter(
                NormalizeNfc(l.Letter),
                NormalizeNfc(l.Name),
                NormalizeNfc(l.Word),
                NormalizeNfc(l.Translation),
                NormalizeNfc(l.Note)))
            .ToList();

        var idx = 1;
        foreach (var block in unitData.Blocks ?? [])
        {
            var blockTitle = NormalizeNfc(block.Title);
            if (string.IsNullOrWhiteSpace(blockTitle))
            {
                continue;
            }

            var mappedBlocks = MapBlocks([block], theoryFallback, examplesFallback);
            foreach (var mb in mappedBlocks)
            {
                if (mb.Examples is not null)
                {
                    allExamples.AddRange(mb.Examples);
                }
            }

            var attachLetters = idx == 1 && letters.Count > 0 ? letters : null;
            sections.Add(new HandbookSection(
                $"sec-{idx++}",
                blockTitle,
                blockTitle,
                string.Empty,
                mappedBlocks,
                attachLetters));
        }

        var quiz = (unitData.Questions ?? [])
            .Select(MapQuestion)
            .Where(q => q is not null)
            .Cast<HandbookQuizQuestion>()
            .ToList();

        var reviewLists = (unitData.ReviewLists ?? [])
            .Select(l => new HandbookReviewList(
                NormalizeNfc(l.Title),
                (l.Items ?? [])
                    .Select(i => new HandbookChecklistItem(NormalizeNfc(i.Term), NormalizeNfc(i.Meaning)))
                    .Where(i => !string.IsNullOrWhiteSpace(i.Term))
                    .ToList()))
            .Where(l => l.Items.Count > 0)
            .ToList();

        var mission = unitData.Mission is not null
            ? new HandbookMission(
                NormalizeNfc(unitData.Mission.Title),
                NormalizeNfc(unitData.Mission.Prompt),
                (unitData.Mission.Criteria ?? []).Select(NormalizeNfc).Where(c => !string.IsNullOrWhiteSpace(c)).ToList())
            : null;

        var practice = BuildExplicitOrFallbackPractice(unitData.Practice, allExamples);
        var objectives = unitData.Objectives is { Count: > 0 }
            ? unitData.Objectives.Select(NormalizeNfc).Where(o => !string.IsNullOrWhiteSpace(o)).Take(6).ToList()
            : sections.Select(s => s.Title).Take(4).ToList();

        return new HandbookLocalizedDocument(
            NormalizeNfc(!string.IsNullOrWhiteSpace(unitData.Place) ? unitData.Place : entry.Place),
            objectives,
            sections,
            practice,
            quiz,
            reviewLists,
            mission);
    }

    private static IReadOnlyDictionary<string, LocalizedMetadataInput>? MapManifestLocalizations(
        Dictionary<string, ManifestLocalizationEntry>? raw)
    {
        if (raw is null || raw.Count == 0)
        {
            return null;
        }

        var mapped = new Dictionary<string, LocalizedMetadataInput>(StringComparer.OrdinalIgnoreCase);
        foreach (var (locale, item) in raw)
        {
            var normLocale = locale?.Trim().ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(normLocale) || item is null)
            {
                continue;
            }

            var title = string.IsNullOrWhiteSpace(item.Title) ? null : Truncate(NormalizeNfc(item.Title), ValidationLimits.TitleMaxLength);
            var summary = string.IsNullOrWhiteSpace(item.Summary) ? null : Truncate(NormalizeNfc(item.Summary), ValidationLimits.SummaryMaxLength);
            var program = string.IsNullOrWhiteSpace(item.Program) ? null : NormalizeNfc(item.Program);
            if (title is not null || summary is not null || program is not null)
            {
                mapped[normLocale] = new LocalizedMetadataInput(title, summary, program);
            }
        }

        return mapped.Count > 0 ? mapped : null;
    }
}
