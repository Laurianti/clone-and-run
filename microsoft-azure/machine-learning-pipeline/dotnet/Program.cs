using System.Diagnostics;
using Azure;
using Azure.Identity;
using Azure.ResourceManager;
using Azure.ResourceManager.MachineLearning;
using Azure.ResourceManager.MachineLearning.Models;

if (args.Length < 3)
{
    Console.Error.WriteLine("Usage: dotnet run --project dotnet -- <subscription ID> <resource group> <workspace> [hidden=8] [epochs=200] [lr=0.01]");
    return 1;
}

Dictionary<string, string> values = new() { ["hidden"] = "8", ["epochs"] = "200", ["lr"] = "0.01" };
foreach (string[] pair in args.Skip(3).Select(a => a.Split('=', 2)))
{
    values[pair[0]] = pair[1];
}

ArmClient arm = new(new DefaultAzureCredential());
MachineLearningWorkspaceResource workspace = arm.GetMachineLearningWorkspaceResource(
    MachineLearningWorkspaceResource.CreateResourceIdentifier(args[0], args[1], args[2]));

// The same three steps and connections as in pipeline.yml, from the registered components.
string Component(string name) => $"{workspace.Id}/components/{name}/versions/1";
object Bind(string source) => new { job_input_type = "literal", value = source };

MachineLearningPipelineJob pipeline = new()
{
    DisplayName = string.Join(" ", values.Select(v => $"{v.Key}={v.Value}")),
    ExperimentName = "iris-pipeline",
    Settings = BinaryData.FromObjectAsJson(new { default_compute = $"{workspace.Id}/computes/cpu-cluster" }),
};
pipeline.Jobs["prepare"] = BinaryData.FromObjectAsJson(new { type = "command", componentId = Component("iris_prepare") });
pipeline.Jobs["train"] = BinaryData.FromObjectAsJson(new
{
    type = "command",
    componentId = Component("iris_train"),
    inputs = new
    {
        train_data = Bind("${{parent.jobs.prepare.outputs.train_data}}"),
        hidden = Bind("${{parent.inputs.hidden}}"),
        epochs = Bind("${{parent.inputs.epochs}}"),
        lr = Bind("${{parent.inputs.lr}}"),
    },
});
pipeline.Jobs["evaluate"] = BinaryData.FromObjectAsJson(new
{
    type = "command",
    componentId = Component("iris_evaluate"),
    inputs = new
    {
        model = Bind("${{parent.jobs.train.outputs.model}}"),
        test_data = Bind("${{parent.jobs.prepare.outputs.test_data}}"),
    },
});
foreach (var (name, value) in values)
{
    pipeline.Inputs[name] = new MachineLearningLiteralJobInput(value);
}

string jobName = $"iris-{DateTime.UtcNow:yyyyMMdd-HHmmss}";
await workspace.GetMachineLearningJobs()
    .CreateOrUpdateAsync(WaitUntil.Completed, jobName, new MachineLearningJobData(pipeline));
Console.WriteLine($"Submitted {jobName}: {pipeline.DisplayName}");

Stopwatch clock = Stopwatch.StartNew();
MachineLearningJobStatus? last = null;
while (true)
{
    MachineLearningJobResource job = await workspace.GetMachineLearningJobAsync(jobName);
    MachineLearningJobProperties state = job.Data.Properties;
    if (state.Status != last)
    {
        last = state.Status;
        Console.WriteLine($"{clock.Elapsed.TotalMinutes,6:0.0} min  {last}");
    }
    if (last == MachineLearningJobStatus.Completed)
    {
        // evaluate.py writes these two tags
        Console.WriteLine($"accuracy {state.Tags["accuracy"]}, registered: {state.Tags["registered"]}");
        return 0;
    }
    if (last == MachineLearningJobStatus.Failed || last == MachineLearningJobStatus.Canceled)
    {
        return 1;
    }
    await Task.Delay(TimeSpan.FromSeconds(30));
}
