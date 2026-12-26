using System.Runtime.InteropServices;
using System.Text.Encodings.Web;
using System.Text.Json;

/// <summary>
/// One indexed source (a file, a wiki page or a work item) as stored on disk: a JSON file under index/,
/// readable in a diff, with the vectors in base64. The SQLite database and the HNSW graph are caches
/// rebuilt from these files.
/// </summary>
public sealed record IndexedSource(string Kind, string Repo, string Path, string Title, string Url, string Model, List<IndexedChunk> Chunks);

public sealed record IndexedChunk(int Number, string Text, string Vector)
{
    public static string Encode(float[] vector) => Convert.ToBase64String(MemoryMarshal.AsBytes(vector.AsSpan()));

    public float[] Decode() => MemoryMarshal.Cast<byte, float>(Convert.FromBase64String(Vector)).ToArray();
}

public static class IndexFiles
{
    private const string Folder = "index";

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>index/{kind}/{repo}/{path}.json, with the characters a file name cannot hold replaced.</summary>
    public static string PathFor(string kind, string repo, string path)
    {
        string safe = string.Join('/', path.Split('/', StringSplitOptions.RemoveEmptyEntries).Select(Sanitize));
        return Path.Combine(Folder, Sanitize(kind), Sanitize(repo), safe + ".json");
    }

    private static string Sanitize(string segment)
    {
        char[] invalid = Path.GetInvalidFileNameChars();
        return new string(segment.Select(c => invalid.Contains(c) ? '_' : c).ToArray());
    }

    public static IEnumerable<string> All() =>
        Directory.Exists(Folder) ? Directory.EnumerateFiles(Folder, "*.json", SearchOption.AllDirectories) : [];

    public static IndexedSource Read(string file) =>
        JsonSerializer.Deserialize<IndexedSource>(File.ReadAllText(file), Json) ?? throw new InvalidOperationException(file + " is empty.");

    public static void Write(string file, IndexedSource source)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, JsonSerializer.Serialize(source, Json) + "\n");
    }
}
