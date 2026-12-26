using System.Text;
using Azure.Identity;
using Microsoft.ML.OnnxRuntime;

Console.OutputEncoding = Encoding.UTF8;
string models = Path.Combine(AppContext.BaseDirectory, "models");

// on Linux virtual machines ONNX Runtime warns at every start that it cannot read the graphics card: errors only
EnvironmentCreationOptions onnx = new() { logId = "search", logLevel = OrtLoggingLevel.ORT_LOGGING_LEVEL_ERROR };
OrtEnv.CreateInstanceWithOptions(ref onnx);

switch (args)
{
    case ["index"]:
        return await IndexAsync(SampleReader.Read());

    case ["index", var organization, var project]:
        return await IndexAsync(await DevOpsReader.ReadAsync(new DefaultAzureCredential(), organization, project));

    case ["search", var question]:
        return await SearchAsync(question);

    default:
        Console.Error.WriteLine("Usage: dotnet run --project dotnet -- index [<organization> <project>] | search <question>");
        return 1;
}

async Task<int> IndexAsync(List<Chunk> chunks)
{
    using HnswStore store = new();
    await IndexBuilder.RunAsync(chunks, store, models);
    return 0;
}

async Task<int> SearchAsync(string question)
{
    if (!Directory.Exists("index"))
    {
        Console.Error.WriteLine("No index in this folder: run the index command first.");
        return 1;
    }

    using HnswStore store = new();
    await store.EnsureAsync();
    using SearchEngine engine = new(store, models);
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
