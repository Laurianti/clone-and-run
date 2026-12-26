using Azure;
using Azure.Search.Documents;
using Azure.Search.Documents.Indexes;
using Azure.Search.Documents.Indexes.Models;
using Azure.Search.Documents.Models;
using OpenAI;
using OpenAI.Embeddings;

/// <summary>Computes the vectors with the model on Foundry, then creates the index again with text and vectors.</summary>
public static class IndexBuilder
{
    public const string IndexName = "pieces";
    public const string EmbeddingModel = "text-embedding-3-small";

    public static async Task RunAsync(List<Chunk> chunks, SearchIndexClient indexes, OpenAIClient models)
    {
        Console.WriteLine($"{chunks.Count} pieces read: " +
            string.Join(", ", chunks.GroupBy(c => c.Kind).OrderBy(g => g.Key).Select(g => $"{g.Count()} {g.Key}")));

        // 1. One vector per piece, in batches.
        EmbeddingClient embedder = models.GetEmbeddingClient(EmbeddingModel);
        List<SearchDocument> documents = [];
        foreach (Chunk[] batch in chunks.Chunk(16))
        {
            OpenAIEmbeddingCollection vectors = await embedder.GenerateEmbeddingsAsync(batch.Select(c => c.Content));
            foreach ((Chunk chunk, OpenAIEmbedding vector) in batch.Zip(vectors))
            {
                documents.Add(new SearchDocument
                {
                    ["id"] = documents.Count.ToString(),
                    ["kind"] = chunk.Kind,
                    ["title"] = chunk.Title,
                    ["url"] = chunk.Url,
                    ["content"] = chunk.Content,
                    ["vector"] = vector.ToFloats().ToArray(),
                });
            }
        }

        // 2. The index. The text fields serve the search by words, the vector field the search by meaning.
        SearchIndex index = new(IndexName)
        {
            Fields =
            {
                new SimpleField("id", SearchFieldDataType.String) { IsKey = true },
                new SimpleField("kind", SearchFieldDataType.String) { IsFilterable = true },
                new SearchableField("title"),
                new SimpleField("url", SearchFieldDataType.String),
                new SearchableField("content"),
                new VectorSearchField("vector", 1536, "default"),
            },
            VectorSearch = new VectorSearch
            {
                Algorithms = { new HnswAlgorithmConfiguration("hnsw") },
                Profiles = { new VectorSearchProfile("default", "hnsw") },
            },
            // the semantic ranker re-orders the candidates by meaning (free plan: 1,000 questions a month)
            SemanticSearch = new SemanticSearch
            {
                Configurations =
                {
                    new SemanticConfiguration("default", new SemanticPrioritizedFields
                    {
                        TitleField = new SemanticField("title"),
                        ContentFields = { new SemanticField("content") },
                    }),
                },
            },
        };

        try
        {
            await indexes.DeleteIndexAsync(IndexName);
        }
        catch (RequestFailedException e) when (e.Status == 404)
        {
            // first run: nothing to delete
        }

        await indexes.CreateIndexAsync(index);

        // 3. The documents.
        SearchClient search = indexes.GetSearchClient(IndexName);
        foreach (SearchDocument[] batch in documents.Chunk(100))
        {
            await search.UploadDocumentsAsync(batch);
        }

        Console.WriteLine($"index '{IndexName}' on Azure AI Search: {documents.Count} documents");
    }
}
