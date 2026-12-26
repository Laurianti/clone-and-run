using System.Diagnostics;
using System.Text.Json;
using Azure;
using Azure.Core;
using Azure.Identity;
using Azure.ResourceManager;
using Azure.ResourceManager.MachineLearning;
using Azure.ResourceManager.MachineLearning.Models;
using Azure.Storage.Blobs;

if (args.Length != 4)
{
    Console.Error.WriteLine("Usage: dotnet run --project dotnet/TrainImageClassifier -- <subscription id> <resource group> <workspace> <images folder>");
    return 1;
}

DefaultAzureCredential credential = new();
ResourceIdentifier workspaceId = MachineLearningWorkspaceResource.CreateResourceIdentifier(args[0], args[1], args[2]);
MachineLearningWorkspaceResource workspace = new ArmClient(credential).GetMachineLearningWorkspaceResource(workspaceId);

// Every workspace has a blob container for its data, called workspaceblobstore.
MachineLearningDatastoreResource datastore = await workspace.GetMachineLearningDatastoreAsync("workspaceblobstore");
var blobs = (MachineLearningAzureBlobDatastore)datastore.Data.Properties;
BlobContainerClient container = new(new Uri($"https://{blobs.AccountName}.blob.core.windows.net/{blobs.ContainerName}"), credential);
string address = $"azureml://subscriptions/{args[0]}/resourcegroups/{args[1]}/workspaces/{args[2]}/datastores/workspaceblobstore/paths/fashion";

// The name of the folder is the class of its images. One image out of five is kept to check the models.
var images = Directory.GetDirectories(args[3])
    .SelectMany(folder => Directory.GetFiles(folder, "*.png").Order().Select((file, i) => new
    {
        File = file,
        Path = $"images/{Path.GetFileName(folder)}/{Path.GetFileName(file)}",
        Class = Path.GetFileName(folder),
        IsCheck = i % 5 == 4,
    }))
    .ToList();
await Parallel.ForEachAsync(images, async (image, stop) =>
    await container.GetBlobClient($"fashion/{image.Path}").UploadAsync(image.File, overwrite: true, stop));

// AutoML reads the images from a table: a line for each image, with its address on Azure and its class.
async Task<MachineLearningTableJobInput> Table(string name, bool isCheck)
{
    string[] lines = images.Where(image => image.IsCheck == isCheck)
        .Select(image => JsonSerializer.Serialize(new { image_url = $"{address}/{image.Path}", label = image.Class }))
        .ToArray();
    const string howToRead = """
        paths:
          - file: ./annotations.jsonl
        transformations:
          - read_json_lines:
              encoding: utf8
              invalid_lines: error
              include_path_column: false
          - convert_column_types:
              - columns: image_url
                column_type: stream_info
        """;
    await container.GetBlobClient($"fashion/{name}/annotations.jsonl").UploadAsync(BinaryData.FromString(string.Join('\n', lines)), overwrite: true);
    await container.GetBlobClient($"fashion/{name}/MLTable").UploadAsync(BinaryData.FromString(howToRead), overwrite: true);
    Console.WriteLine($"{lines.Length} images uploaded for {name}");
    return new MachineLearningTableJobInput(new Uri($"{address}/{name}/"));
}

// Image classification on the two tables. Without a model or a search space,
// AutoML chooses models and hyperparameters by itself for the given number of trials.
ImageClassification task = new(
    await Table("training", isCheck: false),
    new ImageLimitSettings { MaxTrials = 2, MaxConcurrentTrials = 1, Timeout = TimeSpan.FromHours(2) })
{
    TargetColumnName = "label",
    ValidationData = await Table("validation", isCheck: true),
    PrimaryMetric = ClassificationPrimaryMetric.Accuracy,
};
AutoMLJob automl = new(task)
{
    ExperimentName = "fashion-automl",
    ComputeId = new ResourceIdentifier($"{workspaceId}/computes/gpu-cluster"),
};

string version = $"{DateTime.UtcNow:yyyyMMddHHmmss}";
string jobName = $"fashion-{version}";
ArmOperation<MachineLearningJobResource> created = await workspace.GetMachineLearningJobs()
    .CreateOrUpdateAsync(WaitUntil.Completed, jobName, new MachineLearningJobData(automl));
Console.WriteLine($"Submitted {jobName}");
Console.WriteLine(created.Value.Data.Properties.Services["Studio"].Endpoint);

Stopwatch clock = Stopwatch.StartNew();
MachineLearningJobResource job;
MachineLearningJobStatus? last = null;
while (true)
{
    job = await workspace.GetMachineLearningJobAsync(jobName);
    MachineLearningJobStatus? status = job.Data.Properties.Status;
    if (status != last)
    {
        Console.WriteLine($"{clock.Elapsed.TotalMinutes,5:0.0} min  {status}");
        last = status;
    }
    if (status == MachineLearningJobStatus.Completed || status == MachineLearningJobStatus.Failed || status == MachineLearningJobStatus.Canceled)
    {
        break;
    }
    await Task.Delay(TimeSpan.FromSeconds(30));
}
if (last != MachineLearningJobStatus.Completed)
{
    return 1;
}

// AutoML writes in the tags of the job which trial is the best. Its model goes into the workspace for the deployment.
MachineLearningJobResource best = await workspace.GetMachineLearningJobAsync(job.Data.Properties.Tags["automl_best_child_run_id"]);
MachineLearningModelContainerResource models = (await workspace.GetMachineLearningModelContainers().CreateOrUpdateAsync(
    WaitUntil.Completed, "fashion-classifier", new(new MachineLearningModelContainerProperties()))).Value;
await models.GetMachineLearningModelVersions().CreateOrUpdateAsync(
    WaitUntil.Completed, version, new(new MachineLearningModelVersionProperties
    {
        ModelType = "mlflow_model",
        ModelUri = new Uri($"azureml://jobs/{best.Data.Name}/outputs/artifacts/paths/outputs/mlflow-model/"),
    }));
Console.WriteLine($"Best model registered as fashion-classifier, accuracy {best.Data.Properties.Properties["score"]}");
return 0;
