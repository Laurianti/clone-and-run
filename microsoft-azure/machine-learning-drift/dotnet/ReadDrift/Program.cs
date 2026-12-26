using System.Text.Json;
using Azure.Identity;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: dotnet run --project dotnet/ReadDrift -- <container address>");
    return 1;
}

// Every check leaves its distances in a file with the name of the signal in monitor.yml.
BlobContainerClient container = new(new Uri(args[0]), new DefaultAzureCredential());
BlobItem? result = null;
await foreach (BlobItem blob in container.GetBlobsAsync())
{
    if (blob.Name.EndsWith("/signals/data-drift.json") && !(blob.Properties.LastModified < result?.Properties.LastModified))
    {
        result = blob;
    }
}
if (result is null)
{
    Console.Error.WriteLine("No check has finished yet.");
    return 1;
}

BlobDownloadResult file = await container.GetBlobClient(result.Name).DownloadContentAsync();
JsonElement metrics = file.Content.ToObjectFromJson<JsonElement>().GetProperty("metrics");
JsonElement rows = metrics.GetProperty("rowCount");
Console.WriteLine($"{rows.GetProperty("targetCount").GetDouble()} flowers compared with the {rows.GetProperty("baselineCount").GetDouble()} of the training");
foreach (JsonProperty column in metrics.GetProperty("features").EnumerateObject())
{
    JsonElement metric = column.Value.GetProperty("metrics")[0];
    double distance = metric.GetProperty("metricValue").GetDouble();
    double threshold = metric.GetProperty("threshold").GetDouble();
    Console.WriteLine($"{column.Name,-14} {distance:0.000}{(distance > threshold ? "  drift" : "")}");
}
return 0;
