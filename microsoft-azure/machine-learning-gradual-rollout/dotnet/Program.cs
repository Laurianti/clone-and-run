using System.Net.Http.Headers;
using System.Net.Http.Json;
using Azure.Core;
using Azure.Identity;

if (args.Length is not (1 or 2))
{
    Console.Error.WriteLine("Usage: dotnet run --project dotnet -- <scoring-uri> [deployment]");
    return 1;
}

string scoringUri = args[0];
string? deployment = args.Length == 2 ? args[1] : null;

// the same versicolor every time
var request = new
{
    input_data = new
    {
        columns = new[] { "sepal_length", "sepal_width", "petal_length", "petal_width" },
        index = new[] { 0 },
        data = new[] { new[] { 6.0, 2.9, 4.5, 1.5 } },
    },
};

AccessToken token = await new DefaultAzureCredential().GetTokenAsync(
    new TokenRequestContext(["https://ml.azure.com/.default"]));

using HttpClient http = new();
http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
if (deployment is not null)
{
    http.DefaultRequestHeaders.Add("azureml-model-deployment", deployment);
}

Dictionary<string, int> count = [];
Dictionary<string, string> lastAnswer = [];

for (int i = 0; i < 100; i++)
{
    using HttpResponseMessage response = await http.PostAsJsonAsync(scoringUri, request);
    response.EnsureSuccessStatusCode();
    string name = response.Headers.GetValues("azureml-model-deployment").First();
    count[name] = count.GetValueOrDefault(name) + 1;
    lastAnswer[name] = await response.Content.ReadAsStringAsync();
}

foreach (string name in count.Keys.Order())
{
    Console.WriteLine($"{name}: {count[name]} responses, last {lastAnswer[name]}");
}

return 0;
