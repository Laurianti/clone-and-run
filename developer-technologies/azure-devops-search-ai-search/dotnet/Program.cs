using System.Text;
using Azure.Identity;
using Azure.Search.Documents.Indexes;
using CommunityToolkit.VectorData.AzureAISearch;
using Microsoft.ML.OnnxRuntime;

Console.OutputEncoding = Encoding.UTF8;
string models = Path.Combine(AppContext.BaseDirectory, "models");
DefaultAzureCredential credential = new();

// on Linux virtual machines ONNX Runtime warns at every start that it cannot read the graphics card: errors only
EnvironmentCreationOptions onnx = new() { logId = "search", logLevel = OrtLoggingLevel.ORT_LOGGING_LEVEL_ERROR };
OrtEnv.CreateInstanceWithOptions(ref onnx);

switch (args)
{
    case ["index", var service]:
        return await IndexAsync(service, SampleReader.Read());

    case ["index", var service, var organization, var project]:
        return await IndexAsync(service, await DevOpsReader.ReadAsync(credential, organization, project));

    case ["search", var service, var question]:
        return await SearchAsync(service, question);

    default:
        Console.Error.WriteLine("Usage: dotnet run --project dotnet -- index <search service> [<organization> <project>] | search <search service> <question>");
        return 1;
}

// the store is chosen here: another connector of Microsoft.Extensions.VectorData with hybrid search works too
MevdStore Store(string service) => new(
    new AzureAISearchVectorStore(new SearchIndexClient(new Uri(service), credential)).GetCollection<string, PieceRecord>("pieces"));

async Task<int> IndexAsync(string service, List<Chunk> chunks)
{
    Console.WriteLine($"{chunks.Count} pieces read: " +
        string.Join(", ", chunks.GroupBy(c => c.Kind).OrderBy(g => g.Key).Select(g => $"{g.Count()} {g.Key}")));

    using Embedder embedder = new(models);
    List<PieceRecord> records = chunks.Select((chunk, number) => new PieceRecord
    {
        Id = number.ToString(),
        Kind = chunk.Kind,
        Title = chunk.Title,
        Url = chunk.Url,
        Text = chunk.Content,
        Vector = embedder.EmbedPassage(chunk.Content),
    }).ToList();

    await Store(service).ReplaceAsync(records);
    Console.WriteLine($"index 'pieces' on Azure AI Search: {records.Count} documents");
    return 0;
}

async Task<int> SearchAsync(string service, string question)
{
    using SearchEngine engine = new(Store(service), models);
    foreach (Passage passage in await engine.SearchAsync(question))
    {
        // the first line of a passage repeats its title; the rest goes on one line, cut short
        string text = string.Join(' ', passage.Text[(passage.Text.IndexOf('\n') + 1)..].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        Console.WriteLine($"{100 * passage.Score,4:0}%  {passage.Kind}: {passage.Title}");
        Console.WriteLine($"       {passage.Url}");
        Console.WriteLine($"       {(text.Length > 180 ? text[..180] + "..." : text)}");
    }

    return 0;
}
