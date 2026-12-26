/// <summary>Cuts files, wiki pages and work items into pieces of about 1,500 characters, at a line break, with an overlap.</summary>
public static class Chunker
{
    private const int Size = 1500;
    private const int Overlap = 200;

    public static IEnumerable<Chunk> OfFile(string repo, string path, string url, string text)
    {
        string title = $"{repo}{path}";
        return Split(text).Select(piece => new Chunk(KindOf(path), title, url, $"File {title}\n\n{piece}"));
    }

    public static IEnumerable<Chunk> OfWikiPage(string path, string url, string text)
    {
        string title = path.TrimStart('/');
        return Split(text).Select(piece => new Chunk("wiki", title, url, $"Wiki page {title}\n\n{piece}"));
    }

    public static IEnumerable<Chunk> OfWorkItem(WorkItem item, string url) =>
        Split(item.Text).Select(piece => new Chunk("workitem", item.Title, url, piece));

    /// <summary>Source files are "code"; prose in the repository is "doc"; test projects are "test".</summary>
    public static string KindOf(string path)
    {
        if (Path.GetExtension(path).ToLowerInvariant() is ".md" or ".txt")
        {
            return "doc";
        }

        return path.Contains("/tests/", StringComparison.OrdinalIgnoreCase) || path.EndsWith("Tests.cs", StringComparison.Ordinal)
            ? "test"
            : "code";
    }

    private static IEnumerable<string> Split(string text)
    {
        text = text.Replace("\r\n", "\n").Trim();
        if (text.Length <= Size)
        {
            if (text.Length > 0)
            {
                yield return text;
            }

            yield break;
        }

        int start = 0;
        while (start < text.Length)
        {
            int end = Math.Min(start + Size, text.Length);
            if (end < text.Length)
            {
                // cut at the last line break of the window, if it is not too early
                int lineBreak = text.LastIndexOf('\n', end - 1, end - start);
                if (lineBreak > start + Size / 2)
                {
                    end = lineBreak + 1;
                }
            }

            yield return text[start..end];
            if (end >= text.Length)
            {
                yield break;
            }

            start = Math.Max(end - Overlap, start + 1);
        }
    }
}
