using System.ClientModel.Primitives;
using Azure.Identity;
using Azure.Search.Documents;
using Azure.Search.Documents.Indexes;
using Azure.Search.Documents.Indexes.Models;
using Azure.Search.Documents.Models;
using OpenAI;
using OpenAI.Embeddings;

#pragma warning disable OPENAI001 // signing in without a key is marked experimental in the package

if (args.Length != 2)
{
    Console.Error.WriteLine("Usage: dotnet run --project dotnet -- <search endpoint> <models endpoint>");
    return 1;
}

Uri search = new(args[0]);
Uri models = new(args[1]);
const string model = "text-embedding-3-small";
const string indexName = "documents";

DefaultAzureCredential credential = new();

BearerTokenPolicy signIn = new(credential, "https://ai.azure.com/.default");
EmbeddingClient embedder = new(model, signIn, new OpenAIClientOptions { Endpoint = models });

string[] texts =
[
    "A resource group gathers the resources of a solution and is deleted in one go.",
    "Azure Container Apps runs containers without managing machines or Kubernetes.",
    "Azure AI Search indexes documents and finds them by words or by similarity.",
    "Azure Bastion opens the desktop of a virtual machine inside the browser.",
    "A container registry keeps the images the containers start from.",
];

// 1. The index, with a vector field of 1536 numbers.
SearchIndexClient indexClient = new(search, credential);

SearchIndex definition = new(indexName)
{
    Fields =
    {
        new SimpleField("id", SearchFieldDataType.String) { IsKey = true },
        new SearchableField("text"),
        new SearchField("vector", SearchFieldDataType.Collection(SearchFieldDataType.Single))
        {
            IsSearchable = true,
            VectorSearchDimensions = 1536,
            VectorSearchProfileName = "profile",
        },
    },
    VectorSearch = new VectorSearch
    {
        Algorithms = { new HnswAlgorithmConfiguration("hnsw") },
        Profiles = { new VectorSearchProfile("profile", "hnsw") },
    },
};

await indexClient.CreateOrUpdateIndexAsync(definition);
Console.WriteLine($"Index '{indexName}' ready.");

// 2. One vector per text, then the upload.
SearchClient searchClient = new(search, indexName, credential);

List<SearchDocument> documents = [];
for (int i = 0; i < texts.Length; i++)
{
    var vector = await embedder.GenerateEmbeddingAsync(texts[i]);
    documents.Add(new SearchDocument
    {
        ["id"] = (i + 1).ToString(),
        ["text"] = texts[i],
        ["vector"] = vector.Value.ToFloats().ToArray(),
    });
}

await searchClient.UploadDocumentsAsync(documents);
Console.WriteLine($"Uploaded {documents.Count} documents.");

await Task.Delay(TimeSpan.FromSeconds(3)); // new documents take a moment to become searchable

// 3. The question becomes a vector and the three nearest texts come back.
const string question = "how do I remove everything at once?";
var questionVector = await embedder.GenerateEmbeddingAsync(question);

SearchOptions options = new() { Size = 3 };
options.Select.Add("text");
options.VectorSearch = new VectorSearchOptions
{
    Queries =
    {
        new VectorizedQuery(questionVector.Value.ToFloats())
        {
            KNearestNeighborsCount = 3,
            Fields = { "vector" },
        },
    },
};

Console.WriteLine($"\nQuestion: {question}\n");

var results = await searchClient.SearchAsync<SearchDocument>(searchText: null, options);
await foreach (var result in results.Value.GetResultsAsync())
{
    Console.WriteLine($"{result.Score:F4}  {result.Document["text"]}");
}

return 0;
