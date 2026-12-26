using System.Diagnostics;
using Azure;
using Azure.Identity;
using Azure.ResourceManager;
using Azure.ResourceManager.MachineLearning;
using Azure.ResourceManager.MachineLearning.Models;

if (args.Length != 3)
{
    Console.Error.WriteLine("Usage: dotnet run --project dotnet -- <subscription ID> <resource group> <workspace>");
    return 1;
}

ArmClient arm = new(new DefaultAzureCredential());
MachineLearningWorkspaceResource workspace = arm.GetMachineLearningWorkspaceResource(
    MachineLearningWorkspaceResource.CreateResourceIdentifier(args[0], args[1], args[2]));

// The search created from search.yml gives the uploaded train.py, the command, the environment,
// the cluster and the metric to maximize.
MachineLearningSweepJob? wide = await FollowAsync("iris-search");
if (wide is null)
{
    return 1;
}

// Narrower values around the best ones of the first search. Bayesian sampling picks each new
// combination from the results of the previous ones; it accepts choice, uniform and quniform, not loguniform.
BinaryData searchSpace = BinaryData.FromObjectAsJson(new
{
    hidden = new object[] { "choice", new[] { new[] { 8, 16, 32 } } },
    epochs = new object[] { "choice", new[] { new[] { 30, 100, 200 } } },
    lr = new object[] { "uniform", new[] { 0.005, 0.1 } },
});
MachineLearningSweepJob narrow = new(searchSpace, new BayesianSamplingAlgorithm(), wide.Objective, wide.Trial)
{
    ExperimentName = wide.ExperimentName,
    ComputeId = wide.ComputeId,
    Limits = new MachineLearningSweepJobLimits { MaxTotalTrials = 20, MaxConcurrentTrials = 3, Timeout = TimeSpan.FromHours(1) },
};
string jobName = $"iris-narrow-{DateTime.UtcNow:yyyyMMdd-HHmmss}";
await workspace.GetMachineLearningJobs()
    .CreateOrUpdateAsync(WaitUntil.Completed, jobName, new MachineLearningJobData(narrow));
if (await FollowAsync(jobName) is not { } done)
{
    return 1;
}

// The model of the best trial is in its output, in MLflow format.
MachineLearningModelContainerResource models = (await workspace.GetMachineLearningModelContainers().CreateOrUpdateAsync(
    WaitUntil.Completed, "iris-model", new MachineLearningModelContainerData(new MachineLearningModelContainerProperties()))).Value;
string version = models.Data.Properties.NextVersion ?? "1";
await models.GetMachineLearningModelVersions().CreateOrUpdateAsync(
    WaitUntil.Completed, version, new MachineLearningModelVersionData(new MachineLearningModelVersionProperties
    {
        ModelType = "mlflow_model",
        ModelUri = new Uri($"azureml://jobs/{done.Properties["best_child_run_id"]}/outputs/artifacts/paths/model/"),
    }));
Console.WriteLine($"Registered iris-model version {version}");
return 0;

// Waits for the end of a search and prints the accuracy of its trials.
async Task<MachineLearningSweepJob?> FollowAsync(string name)
{
    Console.WriteLine(name);
    Stopwatch clock = Stopwatch.StartNew();
    MachineLearningJobStatus? last = null;
    while (true)
    {
        MachineLearningJobResource job = await workspace.GetMachineLearningJobAsync(name);
        var search = (MachineLearningSweepJob)job.Data.Properties;
        if (search.Status != last)
        {
            last = search.Status;
            Console.WriteLine($"{clock.Elapsed.TotalMinutes,6:0.0} min  {last}");
        }
        if (last == MachineLearningJobStatus.Completed)
        {
            // the trials are jobs called <search>_0, <search>_1 and so on; train.py writes the accuracy in a tag
            List<string> accuracies = [];
            for (int i = 0; i < search.Limits.MaxTotalTrials; i++)
            {
                MachineLearningJobResource trial = await workspace.GetMachineLearningJobAsync($"{name}_{i}");
                if (trial.Data.Properties.Tags.TryGetValue("accuracy", out string? accuracy)) // missing if the search has stopped the trial
                {
                    accuracies.Add(accuracy);
                }
            }
            Console.WriteLine($"Accuracy of {accuracies.Count} trials: {string.Join(" ", accuracies.OrderDescending())}");

            // at the end the search writes the name of its best trial among its properties
            MachineLearningJobResource best = await workspace.GetMachineLearningJobAsync(search.Properties["best_child_run_id"]);
            Console.WriteLine($"Best trial: {best.Data.Name}, {best.Data.Properties.Tags["hyperparameters"]}");
            return search;
        }
        if (last == MachineLearningJobStatus.Failed || last == MachineLearningJobStatus.Canceled)
        {
            return null;
        }
        await Task.Delay(TimeSpan.FromSeconds(30));
    }
}
