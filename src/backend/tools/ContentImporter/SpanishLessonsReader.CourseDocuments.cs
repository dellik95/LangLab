using System.Text;
using System.Text.Json;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Content.Application.Features.Curriculum.Import;

namespace LangLab.ContentImporter;

public sealed partial class SpanishLessonsReader
{
    private ImportedLessonInput BuildFromCourseDocument(CatalogUnitEntry entry, CourseUnitDocument doc)
    {
        var sections = new List<HandbookSection>();
        var quiz = new List<HandbookQuizQuestion>();
        var reviewLists = new List<HandbookReviewList>();
        var words = new List<string>();
        var translations = new List<HandbookPromptExercise>();
        var gaps = new List<HandbookPromptExercise>();
        var objectives = new List<string>();
        var theoryFallback = new List<string>();
        var examplesFallback = new List<string>();

        var sectionIndex = 1;
        foreach (var sec in doc.Sections ?? [])
        {
            var secTitle = NormalizeNfc(!string.IsNullOrWhiteSpace(sec.Title) ? sec.Title : sec.Label);
            var secLabel = NormalizeNfc(sec.Label ?? secTitle);
            var secDesc = NormalizeNfc(sec.Description);

            if (!string.IsNullOrWhiteSpace(secTitle) && objectives.Count < 4)
            {
                objectives.Add(secTitle);
            }

            if (sec.Words is { Count: > 0 })
            {
                words.AddRange(sec.Words.Select(NormalizeNfc).Where(w => !string.IsNullOrWhiteSpace(w)));
            }

            if (sec.Translations is { Count: > 0 })
            {
                foreach (var tr in sec.Translations)
                {
                    var p = NormalizeNfc(tr.Prompt);
                    var s = NormalizeNfc(tr.Solution);
                    if (!string.IsNullOrWhiteSpace(p) && !string.IsNullOrWhiteSpace(s))
                    {
                        translations.Add(new HandbookPromptExercise(p, s));
                    }
                }
            }

            if (sec.Gaps is { Count: > 0 })
            {
                foreach (var g in sec.Gaps)
                {
                    var p = NormalizeNfc(g.Prompt);
                    var s = NormalizeNfc(g.Solution);
                    if (!string.IsNullOrWhiteSpace(p) && !string.IsNullOrWhiteSpace(s))
                    {
                        gaps.Add(new HandbookPromptExercise(p, s));
                    }
                }
            }

            if (sec.Questions is { Count: > 0 })
            {
                foreach (var q in sec.Questions)
                {
                    var mapped = MapQuestion(q);
                    if (mapped is not null)
                    {
                        quiz.Add(mapped);
                    }
                }
            }

            if (sec.Lists is { Count: > 0 })
            {
                foreach (var l in sec.Lists)
                {
                    var items = (l.Items ?? [])
                        .Select(i => new HandbookChecklistItem(NormalizeNfc(i.Term), NormalizeNfc(i.Meaning)))
                        .Where(i => !string.IsNullOrWhiteSpace(i.Term))
                        .ToList();
                    if (items.Count > 0)
                    {
                        reviewLists.Add(new HandbookReviewList(NormalizeNfc(l.Title), items));
                    }
                }
            }

            var blocks = MapBlocks(sec.Blocks, theoryFallback, examplesFallback);
            var letters = (sec.Letters ?? [])
                .Where(l => !string.IsNullOrWhiteSpace(l.Letter))
                .Select(l => new HandbookAlphabetLetter(
                    NormalizeNfc(l.Letter),
                    NormalizeNfc(l.Name),
                    NormalizeNfc(l.Word),
                    NormalizeNfc(l.Translation),
                    NormalizeNfc(l.Note)))
                .ToList();

            if (blocks.Count > 0 || letters.Count > 0)
            {
                sections.Add(new HandbookSection(
                    $"sec-{sectionIndex++}",
                    secLabel,
                    secTitle,
                    secDesc,
                    blocks,
                    letters.Count > 0 ? letters : null));
            }
        }

        var practice = words.Count > 0 || translations.Count > 0 || gaps.Count > 0
            ? new HandbookPractice(words, translations, gaps)
            : null;

        var mission = new HandbookMission(
            "Твоє перше знайомство іспанською",
            "Напиши коротке привітання іспанською: привітайся відповідно до часу доби, представся, скажи звідки ти та ввічливо попрощайся.",
            [
                "Використай щонайменше 3 фрази вітання або ввічливості з уроку.",
                "Перевір іспанські знаки (¿, ¡, ñ, наголоси) за допомогою палітри нижче."
            ]);

        var heroImageUrl = NormalizeMediaUrl(
            !string.IsNullOrWhiteSpace(doc.HeroImage) ? doc.HeroImage
            : !string.IsNullOrWhiteSpace(entry.HeroImage) ? entry.HeroImage
            : doc.Image);

        var handbook = new HandbookDocument(
            ImportConstants.HandbookSchemaVersion,
            NormalizeNfc(entry.Place),
            StarterLessonMinutes,
            ImportConstants.DefaultLessonXpReward,
            objectives,
            sections,
            practice,
            quiz,
            reviewLists,
            mission,
            heroImageUrl);

        return new ImportedLessonInput(
            $"{SourceName}:handbook:unit-{entry.Number:00}",
            $"lesson-{entry.Number:00}-{SanitizeSlug(entry.Id ?? $"u{entry.Number:00}")}",
            Truncate(NormalizeNfc(entry.Title), ValidationLimits.TitleMaxLength),
            Truncate(NormalizeNfc(entry.Intro ?? entry.Place ?? string.Empty), ValidationLimits.SummaryMaxLength),
            string.Join("\n\n", theoryFallback.Take(12)),
            string.Join("\n", examplesFallback.Take(20)),
            entry.Number,
            JsonSerializer.Serialize(handbook, WriteJsonOptions));
    }

    private static async Task<Dictionary<string, CourseUnitDocument>> LoadCourseDocumentsAsync(
        string sourcePath,
        CancellationToken cancellationToken)
    {
        var result = new Dictionary<string, CourseUnitDocument>(StringComparer.OrdinalIgnoreCase);
        var coursePath = Path.Combine(sourcePath, CourseFileName);
        if (!File.Exists(coursePath))
        {
            return result;
        }

        var courseJson = await File.ReadAllTextAsync(coursePath, Encoding.UTF8, cancellationToken);
        var docs = JsonSerializer.Deserialize<List<CourseUnitDocument>>(courseJson, ReadJsonOptions) ?? [];
        foreach (var doc in docs)
        {
            if (!string.IsNullOrWhiteSpace(doc.Id))
            {
                result[doc.Id.Trim()] = doc;
            }
        }

        return result;
    }

    private static string? ResolveUnitFile(string unitsDir, CatalogUnitEntry entry)
    {
        if (!Directory.Exists(unitsDir))
        {
            return null;
        }

        var numbered = Path.Combine(unitsDir, $"unit-{entry.Number:00}.json");
        if (File.Exists(numbered))
        {
            return numbered;
        }

        if (!string.IsNullOrWhiteSpace(entry.Id))
        {
            var byId = ResolveRequiredFile(unitsDir, $"{entry.Id}.json", "catalog.json $.id");
            if (File.Exists(byId))
            {
                return byId;
            }
        }

        return null;
    }
}
