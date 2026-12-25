using System.Text.RegularExpressions;

namespace LangLab.Ai.Application.Features.CourseArchitect;

internal sealed record OutlineLesson(string Title, string Summary);
internal sealed record OutlineModule(string Title, string Summary, List<OutlineLesson> Lessons);
internal sealed record SyllabusOutline(string Title, string Summary, List<OutlineModule> Modules)
{
    // An explicitly numbered syllabus supplies its own ordering and lesson boundaries.
    public static SyllabusOutline? FromMarkdown(string source, string title)
    {
        var modules = new List<OutlineModule>();
        OutlineModule? current = null;
        var readingLessons = false;
        foreach (var raw in source.Split('\n'))
        {
            var line = raw.Trim();
            if (line.StartsWith('#'))
            {
                var heading = line.TrimStart('#').Trim();
                if (Regex.IsMatch(heading, @"^(?:модуль|module|módulo)\s+\d+\b", RegexOptions.IgnoreCase))
                {
                    current = new(heading, "", []);
                    modules.Add(current);
                }
                else current = null;
                readingLessons = false;
                continue;
            }

            if (current is null) continue;
            var cells = line.Trim('|').Split('|', StringSplitOptions.TrimEntries);
            if (!line.StartsWith('|'))
            {
                readingLessons = false;
                if (line.StartsWith("**") && current.Lessons.Count == 0 && current.Summary.Length == 0)
                    modules[^1] = current = current with { Summary = line.Replace("**", "") };
                continue;
            }
            if (cells.Length < 2) continue;
            if (Regex.IsMatch(cells[0], @"^(урок|lesson|lección)$", RegexOptions.IgnoreCase))
                readingLessons = true;
            else if (readingLessons && int.TryParse(cells[0], out _) && cells[1].Length > 0)
                current.Lessons.Add(new(cells[1], string.Join(" | ", cells.Skip(2))));
        }
        if (modules.Count == 0 || modules.Any(m => m.Lessons.Count == 0)) return null;
        var goal = source.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.StartsWith("**Мета:**"));
        return new(title, goal?.Replace("**Мета:**", "").Trim() ?? title, modules);
    }

    public static string FocusSource(string source, string? moduleTitle)
    {
        if (string.IsNullOrWhiteSpace(moduleTitle)) return source;
        var lines = source.Split('\n');
        var start = Array.FindIndex(lines, line => line.TrimStart().StartsWith('#')
            && line.Trim().TrimStart('#').Trim() == moduleTitle);
        if (start < 0) return source;
        var headingLevel = lines[start].TrimStart().TakeWhile(c => c == '#').Count();
        var end = Array.FindIndex(lines, start + 1, line =>
        {
            var depth = line.TrimStart().TakeWhile(c => c == '#').Count();
            return depth > 0 && depth <= headingLevel;
        });
        if (end < 0) end = lines.Length;
        var introEnd = Array.FindIndex(lines, line => Regex.IsMatch(line.Trim(), @"^#+\s+(?:модуль|module|módulo)\s+\d+\b", RegexOptions.IgnoreCase));
        var appendix = Array.FindIndex(lines, end, line =>
        {
            var depth = line.TrimStart().TakeWhile(c => c == '#').Count();
            return depth > 0 && depth < headingLevel;
        });
        return string.Join('\n', lines.Take(Math.Max(0, introEnd))
            .Concat(lines[start..end]).Concat(appendix >= 0 ? lines[appendix..] : []));
    }

    public bool Matches(int modules, int lessons) =>
        Modules is { Count: > 0 } && (modules == 0 || Modules.Count == modules)
        && Modules.All(m => m is not null && !string.IsNullOrWhiteSpace(m.Title) && m.Lessons is { Count: > 0 }
            && (lessons == 0 || m.Lessons.Count == lessons)
            && m.Lessons.All(l => l is not null && !string.IsNullOrWhiteSpace(l.Title)));
}
