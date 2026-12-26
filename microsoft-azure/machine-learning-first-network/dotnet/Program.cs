using System.Net.Http.Headers;
using System.Net.Http.Json;
using Azure.Core;
using Azure.Identity;

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: dotnet run --project dotnet -- <scoring-uri>");
    return 1;
}

string scoringUri = args[0];

var request = new
{
    input_data = new
    {
        columns = new[] { "sepal_length", "sepal_width", "petal_length", "petal_width" },
        index = new[] { 0, 1, 2 },
        data = new[]
        {
            new[] { 5.1, 3.5, 1.4, 0.2 },
            new[] { 6.0, 2.9, 4.5, 1.5 },
            new[] { 6.9, 3.1, 5.4, 2.1 },
        },
    },
};

AccessToken token = await new DefaultAzureCredential().GetTokenAsync(
    new TokenRequestContext(["https://ml.azure.com/.default"]));

using HttpClient http = new();
http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);

HttpResponseMessage response = await http.PostAsJsonAsync(scoringUri, request);
Console.WriteLine($"HTTP {(int)response.StatusCode}");
Console.WriteLine(await response.Content.ReadAsStringAsync());
return response.IsSuccessStatusCode ? 0 : 1;
