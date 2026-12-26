using Azure;
using Azure.Identity;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: dotnet run --project dotnet -- <storage address>");
    return 1;
}

BlobServiceClient storage = new(new Uri(args[0]), new DefaultAzureCredential());
var documents = storage.GetBlobContainerClient("documents");
var archive = storage.GetBlobContainerClient("archive");

Console.WriteLine("Overwrite a file by mistake, then restore it");
var right = await WriteAsync(documents, "contract.txt", "Price: 100 euro");
await WriteAsync(documents, "contract.txt", "Price: 1000 euro");
var last = await RestoreAsync(documents, "contract.txt", right);
await PrintVersionsAsync(documents, "contract.txt");

Console.WriteLine("Delete the file, then recover it");
await DeleteAsync(documents, "contract.txt");
await PrintVersionsAsync(documents, "contract.txt");
await RestoreAsync(documents, "contract.txt", last);

Console.WriteLine("Delete the whole container, then recover it");
await documents.DeleteAsync();
var deleted = await storage.GetBlobContainersAsync(states: BlobContainerStates.Deleted)
    .FirstAsync(container => container.IsDeleted == true);
Console.WriteLine($"  deleted the container {deleted.Name}");
while (true)
{
    try
    {
        await storage.UndeleteBlobContainerAsync(deleted.Name, deleted.VersionId);
        break;
    }
    catch (RequestFailedException e) when (e.ErrorCode == BlobErrorCode.ContainerBeingDeleted)
    {
        await Task.Delay(TimeSpan.FromSeconds(5)); // the deletion is still running: it takes 30 to 45 seconds
    }
}
Console.WriteLine($"  recovered the container {deleted.Name}");
await PrintVersionsAsync(documents, "contract.txt");

Console.WriteLine("Write an invoice, then try to change it and to delete it");
await TryAsync(() => WriteAsync(archive, "invoice.txt", "Invoice 2026/001: 100 euro"));
await TryAsync(() => WriteAsync(archive, "invoice.txt", "Invoice 2026/001: 10 euro"));
await TryAsync(() => DeleteAsync(archive, "invoice.txt"));
await PrintVersionsAsync(archive, "invoice.txt");
return 0;

static async Task<string> WriteAsync(BlobContainerClient container, string name, string text)
{
    var written = await container.GetBlobClient(name).UploadAsync(BinaryData.FromString(text), overwrite: true);
    Console.WriteLine($"  written {name}, version {written.Value.VersionId}");
    return written.Value.VersionId;
}

static async Task<string> RestoreAsync(BlobContainerClient container, string name, string version)
{
    var old = await container.GetBlobClient(name).WithVersion(version).DownloadContentAsync();
    var restored = await container.GetBlobClient(name).UploadAsync(old.Value.Content, overwrite: true);
    Console.WriteLine($"  restored {name} from {version}, new version {restored.Value.VersionId}");
    return restored.Value.VersionId;
}

static async Task DeleteAsync(BlobContainerClient container, string name)
{
    await container.GetBlobClient(name).DeleteAsync();
    Console.WriteLine($"  deleted {name}");
}

static async Task PrintVersionsAsync(BlobContainerClient container, string name)
{
    await foreach (var item in container.GetBlobsAsync(new GetBlobsOptions { States = BlobStates.Version, Prefix = name }))
    {
        var text = await container.GetBlobClient(item.Name).WithVersion(item.VersionId).DownloadContentAsync();
        var state = item.IsLatestVersion == true ? "current" : "previous";
        Console.WriteLine($"  {item.VersionId} {state}: {text.Value.Content}");
    }
}

static async Task TryAsync(Func<Task> operation)
{
    try
    {
        await operation();
    }
    catch (RequestFailedException e) when (e.ErrorCode == BlobErrorCode.BlobImmutableDueToPolicy)
    {
        Console.WriteLine($"  refused: {e.Status} {e.ErrorCode}");
    }
}
