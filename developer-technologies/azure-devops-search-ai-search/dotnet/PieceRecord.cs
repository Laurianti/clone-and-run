using Microsoft.Extensions.VectorData;

/// <summary>
/// One piece as the vector store sees it, through Microsoft.Extensions.VectorData: a key, the data fields
/// and one vector. The connector reads the attributes to create the index on Azure AI Search.
/// </summary>
public sealed class PieceRecord
{
    [VectorStoreKey]
    public string Id { get; set; } = "";

    [VectorStoreData(IsIndexed = true)]
    public string Kind { get; set; } = "";

    [VectorStoreData]
    public string Title { get; set; } = "";

    [VectorStoreData]
    public string Url { get; set; } = "";

    [VectorStoreData(IsFullTextIndexed = true)]
    public string Text { get; set; } = "";

    [VectorStoreVector(Embedder.Dimensions, DistanceFunction = DistanceFunction.CosineSimilarity)]
    public ReadOnlyMemory<float> Vector { get; set; }
}
