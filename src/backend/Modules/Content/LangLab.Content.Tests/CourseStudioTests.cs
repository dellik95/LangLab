using System.IO.Compression;
using System.Text;
using LangLab.Content.Application.Features.Curriculum.Cms;
using LangLab.Content.Domain.Authoring;
using LangLab.Content.Infrastructure.Ingestion;
using Xunit;

namespace LangLab.Content.Tests;

public sealed class CourseStudioTests
{
    private static SourceDocumentExtractorRegistry CreateRegistry() => new([
        new PptxDocumentExtractor(),
        new DocxDocumentExtractor(),
        new PdfDocumentExtractor(),
        new PlainTextDocumentExtractor()
    ]);

    [Fact]
    public async Task PptxExtractor_ReadsSlidesAndSpeakerNotesInNumericOrder()
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            WriteZipText(zip, "ppt/slides/slide2.xml", """
                <p:sld xmlns:p="http://schemas.openxmlformats.org/presentationml/2006/main"
                       xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main">
                  <p:cSld><p:spTree><p:sp><p:txBody><a:p><a:r><a:t>Slide Two: Ordering Tapas</a:t></a:r></a:p></p:txBody></p:sp></p:spTree></p:cSld>
                </p:sld>
                """);
            WriteZipText(zip, "ppt/slides/slide1.xml", """
                <p:sld xmlns:p="http://schemas.openxmlformats.org/presentationml/2006/main"
                       xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main">
                  <p:cSld><p:spTree><p:sp><p:txBody><a:p><a:r><a:t>Slide One: Greetings in Madrid</a:t></a:r></a:p></p:txBody></p:sp></p:spTree></p:cSld>
                </p:sld>
                """);
            WriteZipText(zip, "ppt/notesSlides/notesSlide1.xml", """
                <p:notes xmlns:p="http://schemas.openxmlformats.org/presentationml/2006/main"
                         xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main">
                  <p:cSld><p:spTree><p:sp><p:txBody><a:p><a:r><a:t>Emphasize formal usted vs informal tu.</a:t></a:r></a:p></p:txBody></p:sp></p:spTree></p:cSld>
                </p:notes>
                """);
        }

        var result = await CreateRegistry().ExtractAsync(ms.ToArray(), "madrid-a1.pptx");

        Assert.Equal("pptx", result.SourceFormat);
        Assert.Equal(2, result.UnitCount);
        var idx1 = result.ExtractedText.IndexOf("Slide One: Greetings in Madrid", StringComparison.Ordinal);
        var idx2 = result.ExtractedText.IndexOf("Slide Two: Ordering Tapas", StringComparison.Ordinal);
        Assert.True(idx1 >= 0 && idx2 > idx1, "Slides must be ordered numerically.");
        Assert.Contains("Emphasize formal usted vs informal tu.", result.ExtractedText);
    }

    [Fact]
    public async Task DocxExtractor_ExtractsParagraphsCleanly()
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            WriteZipText(zip, "word/document.xml", """
                <w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">
                  <w:body>
                    <w:p><w:r><w:t>Unit 1: Spanish Cafe Vocabulary</w:t></w:r></w:p>
                    <w:p><w:r><w:t>Un cafe con leche, por favor.</w:t></w:r></w:p>
                  </w:body>
                </w:document>
                """);
        }

        var result = await CreateRegistry().ExtractAsync(ms.ToArray(), "cafe.docx");

        Assert.Equal("docx", result.SourceFormat);
        Assert.Equal(2, result.UnitCount);
        Assert.Contains("Un cafe con leche, por favor.", result.ExtractedText);
    }

    [Fact]
    public async Task PdfExtractor_ExtractsTextFromStream()
    {
        var pdf = "%PDF-1.4\n1 0 obj << /Type /Page >> endobj\n2 0 obj << /Length 48 >> stream\nBT /F1 12 Tf (Hola Mundo Spanish A1 Lesson) Tj ET\nendstream endobj\n%%EOF";
        var bytes = Encoding.Latin1.GetBytes(pdf);

        var result = await CreateRegistry().ExtractAsync(bytes, "lesson.pdf");

        Assert.Equal("pdf", result.SourceFormat);
        Assert.Contains("Hola Mundo Spanish A1 Lesson", result.ExtractedText);
    }

    [Fact]
    public void CourseBlueprint_EnforcesDomainInvariantsAndNormalizesValues()
    {
        var lesson = new BlueprintLesson("Intro", "Summary", "{}", "Theory", "Examples");
        var mod = new BlueprintModule("Module 1", "Summary", [lesson]);

        var bp = CourseBlueprint.Create(
            "  Spanish for Kids!  ",
            null,
            "Fun starter course",
            "ES",
            "uk",
            "a1",
            "kids",
            "playful",
            [mod]);

        Assert.Equal("spanish-for-kids", bp.Slug);
        Assert.Equal("es", bp.TargetLanguage);
        Assert.Equal("A1", bp.LevelCode);
        Assert.Equal("kids", bp.TargetAudience);
        Assert.Equal("playful", bp.PedagogicalStyle);

        Assert.Throws<ArgumentException>(() => CourseBlueprint.Create("A", null, "", "es", "uk", "A1", "adults", "practical", [mod]));
        Assert.Throws<ArgumentException>(() => CourseBlueprint.Create("Valid Title", null, "", "es", "uk", "A1", "adults", "practical", []));
    }

    [Fact]
    public async Task LessonBlocksValidator_AcceptsRichBlockKindsAndRejectsUnknownKind()
    {
        var validJson = """
        {
          "schema": "langlab.handbook.v1",
          "sections": [
            {
              "id": "s1",
              "label": "01",
              "title": "Cafe Dialogue",
              "description": "Practice",
              "blocks": [
                { "kind": "dialogue", "title": "At the cafe", "notes": [] },
                { "kind": "callout", "title": "Cultural note", "notes": [] },
                { "kind": "custom", "title": "My custom card", "notes": [] }
              ]
            }
          ]
        }
        """;

        var invalidJson = """
        {
          "schema": "langlab.handbook.v1",
          "sections": [
            {
              "id": "s1",
              "title": "Bad",
              "blocks": [
                { "kind": "script-injection", "title": "Nope", "notes": [] }
              ]
            }
          ]
        }
        """;

        var validErr = await LessonBlocksValidator.ValidateAsync(validJson, null!);
        var invalidErr = await LessonBlocksValidator.ValidateAsync(invalidJson, null!);

        Assert.Null(validErr);
        Assert.NotNull(invalidErr);
        Assert.Contains("Unsupported block kind", invalidErr);
    }

    [Fact]
    public async Task LessonBlocksValidator_AcceptsLessonV2SchemaAndPageBuilderBlockKinds()
    {
        var v2Json = """
        {
          "schema": "langlab.lesson.v2",
          "sections": [
            {
              "id": "s1",
              "label": "01",
              "title": "Interactive Lesson",
              "description": "Page builder layout",
              "layout": { "columns": 2, "spacing": "normal", "surface": "card" },
              "blocks": [
                { "id": "b1", "kind": "theory", "title": "Intro", "notes": ["Hola"], "layout": { "variant": "card", "colSpan": 1 }, "style": { "accent": "primary" } },
                { "id": "b2", "kind": "practice", "title": "Drill", "notes": [], "practice": { "words": ["hola"], "gaps": [], "translations": [] } },
                { "id": "b3", "kind": "quiz", "title": "Check", "notes": [], "quiz": [] },
                { "id": "b4", "kind": "review-list", "title": "Checklist", "notes": [], "reviewList": { "title": "Words", "items": [] } },
                { "id": "b5", "kind": "mission", "title": "Final Task", "notes": [], "mission": { "title": "Write", "prompt": "Say hi", "criteria": [] } },
                { "id": "b6", "kind": "games", "title": "Games", "notes": [] },
                { "id": "b7", "kind": "divider", "title": "", "notes": [] }
              ]
            }
          ]
        }
        """;

        var error = await LessonBlocksValidator.ValidateAsync(v2Json, null!);
        Assert.Null(error);
    }

    private static void WriteZipText(ZipArchive archive, string entryPath, string content)
    {
        var entry = archive.CreateEntry(entryPath);
        using var writer = new StreamWriter(entry.Open(), Encoding.UTF8);
        writer.Write(content);
    }
}
