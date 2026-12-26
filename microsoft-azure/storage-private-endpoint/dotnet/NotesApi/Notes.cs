using System.Net;
using Azure.Storage.Blobs;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;

namespace NotesApi;

public class Notes(BlobServiceClient storage)
{
    private readonly BlobContainerClient container = storage.GetBlobContainerClient("notes");

    // Saves the text of the request in a file.
    [Function("SaveNote")]
    public async Task<IActionResult> Save(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "notes/{name}")] HttpRequest request, string name)
    {
        await container.CreateIfNotExistsAsync();
        var text = await BinaryData.FromStreamAsync(request.Body);
        await container.GetBlobClient(name).UploadAsync(text, overwrite: true);
        return new CreatedResult($"/api/notes/{name}", new { name });
    }

    // Lists the files, with the addresses that the name of the storage account has inside the network.
    [Function("ListNotes")]
    public async Task<IActionResult> List(
        [HttpTrigger(AuthorizationLevel.Function, "get", Route = "notes")] HttpRequest request)
    {
        var host = storage.Uri.Host;
        var addresses = await Dns.GetHostAddressesAsync(host);
        var notes = new List<string>();
        if (await container.ExistsAsync())
        {
            await foreach (var blob in container.GetBlobsAsync())
                notes.Add(blob.Name);
        }
        return new OkObjectResult(new { host, addresses = addresses.Select(address => address.ToString()), notes });
    }
}
