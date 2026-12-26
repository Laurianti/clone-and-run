using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Azure.Core;
using Azure.Identity;

if (args.Length != 2)
{
    Console.Error.WriteLine("Usage: dotnet run --project dotnet/ClassifyImages -- <endpoint address> <images folder>");
    return 1;
}

// One request with all the images, each one as base64 text.
string[] files = Directory.GetFiles(args[1], "*.png").Order().ToArray();
var request = new
{
    input_data = new
    {
        columns = new[] { "image" },
        data = files.Select(f => Convert.ToBase64String(File.ReadAllBytes(f))).ToArray(),
    },
};

AccessToken token = await new DefaultAzureCredential().GetTokenAsync(new TokenRequestContext(["https://ml.azure.com/.default"]));
using HttpClient http = new();
http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);

using HttpResponseMessage response = await http.PostAsJsonAsync(args[0], request);
if (!response.IsSuccessStatusCode)
{
    Console.Error.WriteLine($"HTTP {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
    return 1;
}

// For each image the endpoint returns the classes and their probabilities.
JsonElement[] results = (await response.Content.ReadFromJsonAsync<JsonElement[]>())!;
for (int i = 0; i < files.Length; i++)
{
    string[] labels = results[i].GetProperty("labels").Deserialize<string[]>()!;
    double[] probs = results[i].GetProperty("probs").Deserialize<double[]>()!;
    int best = Array.IndexOf(probs, probs.Max());
    Console.WriteLine($"{Path.GetFileName(files[i]),-14} {labels[best],-10} {probs[best]:P0}");
}
return 0;
