using System.ClientModel.Primitives;
using System.Text;
using Azure.Identity;
using Azure.Search.Documents.Indexes;
using OpenAI;

#pragma warning disable OPENAI001 // signing in without a key is marked experimental in the package

Console.OutputEncoding = Encoding.UTF8;
DefaultAzureCredential credential = new();

switch (args)
{
    case ["index", var search, var models]:
        await IndexBuilder.RunAsync(SampleReader.Read(), Indexes(search), Models(models));
        return 0;

    case ["index", var search, var models, var organization, var project]:
        await IndexBuilder.RunAsync(await DevOpsReader.ReadAsync(credential, organization, project), Indexes(search), Models(models));
        return 0;

    case ["ask", var search, var models, var question]:
        await Assistant.AnswerAsync(question, Indexes(search), Models(models));
        return 0;

    default:
        Console.Error.WriteLine("Usage: dotnet run --project dotnet -- index <search service> <models> [<organization> <project>] | ask <search service> <models> <question>");
        return 1;
}

SearchIndexClient Indexes(string endpoint) => new(new Uri(endpoint), credential);

OpenAIClient Models(string endpoint) => new(
    new BearerTokenPolicy(credential, "https://ai.azure.com/.default"),
    new OpenAIClientOptions { Endpoint = new Uri(endpoint) });
