using Azure;
using Azure.Identity;
using Azure.Storage.Blobs;

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: dotnet run --project dotnet/DirectRead -- <storage address>");
    return 1;
}

BlobServiceClient storage = new(new Uri(args[0]), new DefaultAzureCredential());

try
{
    await foreach (var blob in storage.GetBlobContainerClient("notes").GetBlobsAsync())
        Console.WriteLine(blob.Name);
}
catch (RequestFailedException e)
{
    Console.WriteLine($"refused: {e.Status} {e.ErrorCode}");
}
return 0;
