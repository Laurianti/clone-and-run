using System.Diagnostics;
using Azure.Identity;
using Azure.ResourceManager;
using Azure.ResourceManager.MachineLearning;
using Azure.ResourceManager.MachineLearning.Models;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;

if (args.Length != 4)
{
    Console.Error.WriteLine("Usage: dotnet run --project dotnet -- <subscription ID> <resource group> <workspace> <CSV file>");
    return 1;
}

DefaultAzureCredential credential = new();
ArmClient arm = new(credential);
MachineLearningWorkspaceResource workspace = arm.GetMachineLearningWorkspaceResource(
    MachineLearningWorkspaceResource.CreateResourceIdentifier(args[0], args[1], args[2]));

// Uploads the CSV file to the new-data folder of the workspace storage.
MachineLearningDatastoreResource datastore = await workspace.GetMachineLearningDatastoreAsync("workspaceblobstore");
var store = (MachineLearningAzureBlobDatastore)datastore.Data.Properties;
BlobContainerClient container = new(new Uri($"https://{store.AccountName}.blob.core.windows.net/{store.ContainerName}"), credential);
BlobClient blob = container.GetBlobClient($"new-data/{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Path.GetFileName(args[3])}");
BlobContentInfo uploaded = await blob.UploadAsync(args[3]);
Console.WriteLine($"Uploaded {blob.Name}");

// From here on the program only looks: the new file starts the Logic App, and the Logic App starts the pipeline.
Stopwatch clock = Stopwatch.StartNew();
MachineLearningJobResource? job = null;
while (job is null)
{
    if (clock.Elapsed > TimeSpan.FromMinutes(10))
    {
        Console.Error.WriteLine("No pipeline after 10 minutes: look at the run history of the Logic App.");
        return 1;
    }
    await Task.Delay(TimeSpan.FromSeconds(5));
    job = await workspace.GetMachineLearningJobs().GetAllAsync()
        .FirstOrDefaultAsync(j => j.Data.SystemData.CreatedOn > uploaded.LastModified);
}
Console.WriteLine($"{clock.Elapsed.TotalMinutes,6:0.0} min  {job.Data.Name}");

MachineLearningJobStatus? last = null;
while (true)
{
    job = await job.GetAsync();
    MachineLearningJobProperties state = job.Data.Properties;
    if (state.Status != last)
    {
        last = state.Status;
        Console.WriteLine($"{clock.Elapsed.TotalMinutes,6:0.0} min  {last}");
    }
    if (last == MachineLearningJobStatus.Completed)
    {
        // compare.py writes these tags
        string Tag(string name) => state.Tags.TryGetValue(name, out string? value) ? value : "none";
        Console.WriteLine($"Accuracy: new model {Tag("new_accuracy")}, model in use {Tag("current_accuracy")}");
        Console.WriteLine($"Registered: {Tag("registered")}");
        return 0;
    }
    if (last == MachineLearningJobStatus.Failed || last == MachineLearningJobStatus.Canceled)
    {
        return 1;
    }
    await Task.Delay(TimeSpan.FromSeconds(30));
}
