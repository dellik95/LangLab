namespace LangLab.Ai.Application.Features.CourseArchitect;

internal sealed record HandbookTable(string[] Headers, string[][] Rows)
{
    public static IEnumerable<HandbookTable> ReadMarkdown(string source)
    {
        var lines = source.Split('\n').Select(l => l.Trim()).ToArray();
        for (var i = 0; i + 1 < lines.Length; i++)
        {
            if (!lines[i].StartsWith('|') || !lines[i + 1].StartsWith('|')) continue;
            var headers = Cells(lines[i]);
            var divider = Cells(lines[i + 1]);
            if (divider.Length != headers.Length || !divider.All(c => c.Trim(':') is { Length: >= 3 } d && d.All(ch => ch == '-'))) continue;
            i += 2;
            var rows = new List<string[]>();
            while (i < lines.Length && lines[i].StartsWith('|'))
            {
                var cells = Cells(lines[i++]);
                if (cells.Length == headers.Length) rows.Add(cells);
            }
            if (rows.Count > 0) yield return new(headers, rows.ToArray());
            i--;
        }
    }

    public static HandbookTable FromGenerated(string[] headers, string[][] rows, HandbookTable[] source)
    {
        var comparer = StringComparer.OrdinalIgnoreCase;
        var generated = rows.Where(row => row is not null && row.Length == headers.Length && !row.SequenceEqual(headers, comparer)).ToArray();
        // Keep a complete source paradigm when the model gives only sample rows of the same table.
        var matches = source.Where(t => t.Headers.SequenceEqual(headers, comparer) && t.Rows.Length > generated.Length
            && generated.Length >= 2 && generated.All(g => t.Rows.Any(r => r.SequenceEqual(g, comparer)))).Take(2).ToArray();
        return matches.Length == 1 ? matches[0] : new(headers, generated);
    }

    private static string[] Cells(string row) => row.Trim('|').Split('|', StringSplitOptions.TrimEntries);
}
