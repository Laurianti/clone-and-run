using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Net.Http.Headers;
using Azure.Core;
using Azure.Identity;
using Azure.Monitor.OpenTelemetry.AspNetCore;
using Azure.Monitor.Query.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;

if (args.Length != 3)
{
    Console.Error.WriteLine("Usage: dotnet run --project dotnet -- <scoring-uri> <connection-string> <log-workspace-id>");
    return 1;
}

string scoringUri = args[0];
string connectionString = args[1];
string logWorkspaceId = args[2];
string[] species = ["setosa", "versicolor", "virginica"];

DefaultAzureCredential credential = new();

var builder = WebApplication.CreateBuilder();
builder.Logging.SetMinimumLevel(LogLevel.Warning);
builder.WebHost.UseUrls("http://127.0.0.1:0"); // any free port
builder.Services.AddOpenTelemetry()
    .ConfigureResource(resource => resource.AddService("iris-api"))
    .UseAzureMonitor(options =>
    {
        options.ConnectionString = connectionString;
        options.Credential = credential;
    })
    .WithMetrics(metrics => metrics.AddMeter("Iris"));

var app = builder.Build();

AccessToken token = await credential.GetTokenAsync(new TokenRequestContext(["https://ml.azure.com/.default"]));
HttpClient model = new();
model.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);

Meter meter = new("Iris");
Counter<long> predictions = meter.CreateCounter<long>("iris.predictions");

app.MapPost("/classify", async (Dictionary<string, double> flower) =>
{
    var body = new { input_data = new { columns = flower.Keys, index = new[] { 0 }, data = new[] { flower.Values } } };
    using HttpResponseMessage response = await model.PostAsJsonAsync(scoringUri, body);
    if (!response.IsSuccessStatusCode)
    {
        return Results.StatusCode(502);
    }

    double[][]? probabilities = await response.Content.ReadFromJsonAsync<double[][]>();
    string name = species[probabilities![0].Index().MaxBy(p => p.Item).Index];
    Activity.Current?.SetTag("iris.species", name);
    predictions.Add(1, new KeyValuePair<string, object?>("species", name));
    return Results.Ok(new { species = name });
});

DateTimeOffset start = DateTimeOffset.UtcNow;
await app.StartAsync();
string api = $"{app.Urls.Single()}/classify";

Console.WriteLine("Two clients call the API for a minute");
Dictionary<string, int>[] counts = await Task.WhenAll(Traffic.SendAsync(api, broken: false), Traffic.SendAsync(api, broken: true));
Console.WriteLine($"  correct client: {Format(counts[0])}");
Console.WriteLine($"  broken client: {Format(counts[1])}");

await app.StopAsync();
await app.DisposeAsync(); // sends what is still in memory

Console.WriteLine("Waiting for the data to reach Application Insights");
Report report = new(new LogsQueryClient(credential), logWorkspaceId, start);
await report.WaitAsync(requests: counts.Sum(c => c.Values.Sum()), predictions: counts[0].Values.Sum());
await report.PrintAsync();

return 0;

static string Format(Dictionary<string, int> count) =>
    string.Join(", ", count.OrderBy(c => c.Key).Select(c => $"{c.Key} {c.Value}"));
