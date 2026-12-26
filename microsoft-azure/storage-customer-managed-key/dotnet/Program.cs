using Azure;
using Azure.Identity;
using Azure.Security.KeyVault.Keys;
using Azure.Storage.Blobs;

if (args.Length != 2)
{
    Console.Error.WriteLine("Usage: dotnet run --project dotnet -- <storage address> <key vault address>");
    return 1;
}

DefaultAzureCredential signIn = new();
BlobServiceClient storage = new(new Uri(args[0]), signIn);
KeyClient vault = new(new Uri(args[1]), signIn);

var container = storage.GetBlobContainerClient("documents");
await container.CreateIfNotExistsAsync();
var blob = container.GetBlobClient("secret.txt");
await blob.UploadAsync(BinaryData.FromString("Written with a key of my own"), overwrite: true);
KeyProperties key = (await vault.GetKeyAsync("storage-key")).Value.Properties;

await WaitUntilAsync(readable: true);
await TurnKeyAsync(on: false);
await WaitUntilAsync(readable: false);
await TurnKeyAsync(on: true);
await WaitUntilAsync(readable: true);
return 0;

async Task TurnKeyAsync(bool on)
{
    key.Enabled = on;
    await vault.UpdateKeyPropertiesAsync(key);
    Print(on ? "key turned on" : "key turned off");
}

// reads the file every 5 seconds until the storage gives the expected answer
async Task WaitUntilAsync(bool readable)
{
    while (true)
    {
        try
        {
            var content = await blob.DownloadContentAsync();
            if (readable)
            {
                Print($"read: {content.Value.Content}");
                return;
            }
        }
        catch (RequestFailedException e) when (e.ErrorCode == "KeyVaultEncryptionKeyNotFound")
        {
            if (!readable)
            {
                Print($"refused: {e.Status} {e.ErrorCode}");
                return;
            }
        }
        await Task.Delay(TimeSpan.FromSeconds(5));
    }
}

static void Print(string text) => Console.WriteLine($"{DateTime.Now:HH:mm:ss} {text}");
