using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.VectorData;

/// <summary>
/// One piece as the vector store sees it, through Microsoft.Extensions.VectorData: a key, the data
/// fields and one vector. The same class works with every connector; the attributes tell each store
/// what to index.
/// </summary>
public sealed class PieceRecord
{
    [VectorStoreKey]
    public string Id { get; set; } = "";

    [VectorStoreData(IsIndexed = true)]
    public string Kind { get; set; } = "";

    [VectorStoreData]
    public string Repo { get; set; } = "";

    [VectorStoreData]
    public string Path { get; set; } = "";

    [VectorStoreData]
    public string Title { get; set; } = "";

    [VectorStoreData]
    public string Url { get; set; } = "";

    [VectorStoreData]
    public int Number { get; set; }

    [VectorStoreData(IsFullTextIndexed = true)]
    public string Text { get; set; } = "";

    [VectorStoreVector(Embedder.Dimensions, DistanceFunction = DistanceFunction.CosineSimilarity)]
    public ReadOnlyMemory<float> Vector { get; set; }

    /// <summary>Stable key: the same piece of the same source gets the same id at every run.</summary>
    public static string IdFor(string kind, string repo, string path, int number) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{kind}|{repo}|{path}|{number}")));

    /// <summary>The records of one file of index/.</summary>
    public static IEnumerable<PieceRecord> From(IndexedSource source) =>
        source.Chunks.Select(chunk => new PieceRecord
        {
            Id = IdFor(source.Kind, source.Repo, source.Path, chunk.Number),
            Kind = source.Kind,
            Repo = source.Repo,
            Path = source.Path,
            Title = source.Title,
            Url = source.Url,
            Number = chunk.Number,
            Text = chunk.Text,
            Vector = chunk.Decode(),
        });
}
