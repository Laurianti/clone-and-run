using System.Diagnostics;
using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Azure;
using Azure.Core;
using Azure.Identity;
using Azure.ResourceManager;
using Azure.ResourceManager.MachineLearning;
using Azure.ResourceManager.MachineLearning.Models;
using Azure.ResourceManager.Models;
using Azure.Storage.Blobs;

if (args.Length < 3)
{
    Console.Error.WriteLine("Usage: dotnet run --project dotnet -- <subscription ID> <resource group> <workspace> [hidden=8] [epochs=200] [lr=0.01]");
    return 1;
}

const double minAccuracy = 0.9;
Dictionary<string, string> values = new() { ["hidden"] = "8", ["epochs"] = "200", ["lr"] = "0.01" };
foreach (string[] pair in args.Skip(3).Select(a => a.Split('=', 2)))
{
    values[pair[0]] = pair[1];
}

DefaultAzureCredential credential = new();
ArmClient arm = new(credential);
MachineLearningWorkspaceResource workspace = await arm.GetMachineLearningWorkspaceResource(
    MachineLearningWorkspaceResource.CreateResourceIdentifier(args[0], args[1], args[2])).GetAsync();
Stopwatch clock = Stopwatch.StartNew();
void Log(string text) => Console.WriteLine($"{clock.Elapsed.TotalMinutes,6:0.0} min  {text}");

// 1. Upload train.py and train the model on the cluster.
string jobName = $"iris-{DateTime.UtcNow:yyyyMMdd-HHmmss}";
MachineLearningDatastoreResource datastore = await workspace.GetMachineLearningDatastoreAsync("workspaceblobstore");
var store = (MachineLearningAzureBlobDatastore)datastore.Data.Properties;
BlobContainerClient container = new(new Uri($"https://{store.AccountName}.blob.core.windows.net/{store.ContainerName}"), credential);
await container.GetBlobClient($"{jobName}/train.py").UploadAsync("train.py");

MachineLearningCodeContainerResource codes = arm.GetMachineLearningCodeContainerResource(
    MachineLearningCodeContainerResource.CreateResourceIdentifier(args[0], args[1], args[2], jobName));
MachineLearningCodeVersionResource code = (await codes.GetMachineLearningCodeVersions().CreateOrUpdateAsync(
    WaitUntil.Completed, "1", new(new MachineLearningCodeVersionProperties { CodeUri = new($"{container.Uri}/{jobName}") }))).Value;

string arguments = string.Join(" ", values.Select(v => $"--{v.Key} {v.Value}"));
MachineLearningCommandJob training = new(
    $"pip install scikit-learn && python train.py {arguments}",
    new("azureml://registries/azureml/environments/acpt-pytorch-2.8-cuda12.6/versions/22"))
{
    CodeId = code.Id,
    ComputeId = new($"{workspace.Id}/computes/cpu-cluster"),
    ExperimentName = "iris-release",
};
MachineLearningJobResource job = (await workspace.GetMachineLearningJobs().CreateOrUpdateAsync(
    WaitUntil.Completed, jobName, new(training))).Value;
Log($"training {jobName} {arguments}");
while (job.Data.Properties.Status != MachineLearningJobStatus.Completed)
{
    if (job.Data.Properties.Status == MachineLearningJobStatus.Failed || job.Data.Properties.Status == MachineLearningJobStatus.Canceled)
    {
        Log($"training {job.Data.Properties.Status}");
        return 1;
    }
    await Task.Delay(TimeSpan.FromSeconds(30));
    job = await job.GetAsync();
}

// 2. Go on only if the model is accurate enough.
string accuracy = job.Data.Properties.Tags["accuracy"];
Log($"accuracy {accuracy}");
if (double.Parse(accuracy, CultureInfo.InvariantCulture) < minAccuracy)
{
    Log($"below {minAccuracy}: not released, the endpoint stays as it is");
    return 0;
}

// 3. Register the model as the next version.
MachineLearningModelContainerResource models = (await workspace.GetMachineLearningModelContainers().CreateOrUpdateAsync(
    WaitUntil.Completed, "iris-model", new(new MachineLearningModelContainerProperties()))).Value;
string version = models.Data.Properties.NextVersion ?? "1";
MachineLearningModelVersionResource model = (await models.GetMachineLearningModelVersions().CreateOrUpdateAsync(
    WaitUntil.Completed, version, new(new MachineLearningModelVersionProperties
    {
        ModelType = "mlflow_model",
        ModelUri = new($"azureml://jobs/{jobName}/outputs/artifacts/paths/model/"),
    }))).Value;
Log($"registered iris-model version {version}");

// 4. Deploy it next to the version in use, with no traffic. The first release creates the endpoint.
MachineLearningOnlineEndpointCollection endpoints = workspace.GetMachineLearningOnlineEndpoints();
string endpointName = $"iris-{args[2]}";
if (!await endpoints.ExistsAsync(endpointName))
{
    MachineLearningOnlineEndpointProperties properties = new(MachineLearningEndpointAuthMode.AadToken); // no keys
    await endpoints.CreateOrUpdateAsync(WaitUntil.Completed, endpointName,
        new(workspace.Data.Location, properties) { Identity = new(ManagedServiceIdentityType.SystemAssigned) });
    Log($"endpoint {endpointName} created");
}
MachineLearningOnlineEndpointResource endpoint = await endpoints.GetAsync(endpointName);
MachineLearningOnlineDeploymentCollection deployments = endpoint.GetMachineLearningOnlineDeployments();
string name = $"iris-{version}";
Log($"deploying {name} with no traffic");
MachineLearningOnlineDeploymentResource deployment = (await deployments.CreateOrUpdateAsync(
    WaitUntil.Completed, name, new(endpoint.Data.Location, new MachineLearningManagedOnlineDeployment
    {
        Model = model.Id,
        InstanceType = "Standard_E2s_v3",
    })
    { Sku = new("Default") { Tier = MachineLearningSkuTier.Standard, Capacity = 1 } })).Value;

// 5. Ask the new version about three flowers of known species: setosa (0), versicolor (1), virginica (2).
double[][] flowers = [[5.1, 3.5, 1.4, 0.2], [6.0, 2.9, 4.5, 1.5], [6.9, 3.1, 5.4, 2.1]];
AccessToken token = await credential.GetTokenAsync(new(["https://ml.azure.com/.default"]));
using HttpClient http = new();
http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
http.DefaultRequestHeaders.Add("azureml-model-deployment", name); // this version, even if it has no traffic yet
HttpResponseMessage response = await http.PostAsJsonAsync(endpoint.Data.Properties.ScoringUri, new
{
    input_data = new
    {
        columns = new[] { "sepal_length", "sepal_width", "petal_length", "petal_width" },
        index = new[] { 0, 1, 2 },
        data = flowers,
    },
});
response.EnsureSuccessStatusCode();
Dictionary<string, double>[] results = (await response.Content.ReadFromJsonAsync<Dictionary<string, double>[]>())!;
int wrong = 0;
for (int i = 0; i < results.Length; i++)
{
    string predicted = results[i].MaxBy(p => p.Value).Key;
    bool right = predicted == i.ToString();
    wrong += right ? 0 : 1;
    Log($"flower {i}: expected {i}, got {predicted} at {results[i][predicted]:P0} {(right ? "ok" : "WRONG")}");
}
if (wrong > 0)
{
    await deployment.DeleteAsync(WaitUntil.Completed);
    Log($"{wrong} wrong: {name} deleted, the traffic stays as it was");
    return 1;
}

// 6. Move all the traffic to the new version and delete the old ones.
endpoint.Data.Properties.Traffic = new Dictionary<string, int> { [name] = 100 };
await endpoints.CreateOrUpdateAsync(WaitUntil.Completed, endpointName, endpoint.Data);
Log($"{name} has all the traffic");
await foreach (MachineLearningOnlineDeploymentResource old in deployments.GetAllAsync().Where(d => d.Data.Name != name))
{
    await old.DeleteAsync(WaitUntil.Completed);
    Log($"{old.Data.Name} deleted");
}
return 0;
