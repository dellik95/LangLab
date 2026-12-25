using LangLab.Ai.Application.Features.CourseArchitect;
using Xunit;

namespace LangLab.Ai.Tests;

public sealed class CourseStudioMaterialTests
{
    [Fact]
    public void ReadsAllSyllabusLessonsAndKeepsTheReferenceAppendix()
    {
        var modules = Enumerable.Range(1, 12).Select(n => $"### Модуль {n}. Topic {n}\n| Урок | Тема | Ціль |\n|---|---|---|\n"
            + string.Join("\n", Enumerable.Range(1, 5).Select(i => $"| {i} | Lesson {n}.{i} | Outcome |")));
        var source = "# Course\n" + string.Join("\n", modules) + "\n## Grammar reference\nReference text";
        var outline = SyllabusOutline.FromMarkdown(source, "Course")!;
        Assert.True(outline.Matches(12, 5));
        Assert.Equal("Lesson 12.5", outline.Modules[^1].Lessons[^1].Title);
        var focused = SyllabusOutline.FocusSource(source, outline.Modules[^1].Title);
        Assert.Contains("Lesson 12.5", focused);
        Assert.Contains("Reference text", focused);
        Assert.DoesNotContain("Lesson 11.1", focused);
    }

    [Fact]
    public void RestoresCompleteMatchingSourceTableAndRemovesDuplicateHeader()
    {
        string[] headers = ["Letter", "Name"];
        var source = HandbookTable.ReadMarkdown("| Letter | Name |\n|---|---|\n| A | a |\n| B | be |\n| C | ce |").ToArray();
        var table = HandbookTable.FromGenerated(headers, [headers, ["A", "a"], ["C", "ce"]], source);
        Assert.Equal(3, table.Rows.Length);
        Assert.Equal("be", table.Rows[1][1]);
    }
}
