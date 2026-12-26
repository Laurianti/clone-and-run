using System.ClientModel;
using Azure.AI.Extensions.OpenAI;
using Azure.AI.Projects;
using Azure.Identity;
using OpenAI.Files;
using OpenAI.FineTuning;

#pragma warning disable OPENAI001 // fine-tuning is marked experimental in the package

if (args.Length != 3)
{
    Console.Error.WriteLine("Usage: dotnet run --project dotnet/Train -- <project endpoint> <training file> <validation file>");
    return 1;
}

AIProjectClient project = new(new Uri(args[0]), new DefaultAzureCredential());
OpenAIFileClient files = project.ProjectOpenAIClient.GetOpenAIFileClient();
FineTuningClient fineTuning = project.ProjectOpenAIClient.GetFineTuningClient();

// The training runs on Azure: if this program stops, the next run follows the same job.
FineTuningJob? job = await fineTuning.GetJobsAsync().FirstOrDefaultAsync(
    j => j.Status != FineTuningStatus.Failed && j.Status != FineTuningStatus.Cancelled);

if (job is null)
{
    // The package has no property for the training type, so the request is written as JSON.
    BinaryContent request = BinaryContent.CreateJson(new
    {
        model = "qwen3-32b",
        training_file = await UploadAsync(args[1]),
        validation_file = await UploadAsync(args[2]),
        suffix = "requests",
        trainingType = "GlobalStandard",
        method = new
        {
            type = "supervised",
            supervised = new
            {
                // The defaults are 2 epochs in batches of 32: with 50 examples, 4 steps in all.
                hyperparameters = new { n_epochs = 5, batch_size = 8 },
            },
        },
    });
    job = await fineTuning.FineTuneAsync(request, waitUntilCompleted: false, options: null);
}

HashSet<string> printed = [];
while (true)
{
    try
    {
        await job.UpdateStatusAsync();

        // The newest event comes first.
        await foreach (FineTuningEvent step in job.GetEventsAsync(new GetEventsOptions { PageSize = 100 }).Reverse())
        {
            if (printed.Add(step.Id))
            {
                Console.WriteLine($"{step.CreatedAt.ToLocalTime():HH:mm:ss}  {step.Message}");
            }
        }

        if (job.HasCompleted)
        {
            return job.Status == FineTuningStatus.Succeeded ? 0 : 1;
        }
    }
    catch (Exception e) when (e is AggregateException or AuthenticationFailedException)
    {
        // The wait is long: a computer that sleeps, or a network that drops, must not end it.
        Console.WriteLine($"{DateTime.Now:HH:mm:ss}  Trying again: {(e.InnerException ?? e).Message}");
    }

    await Task.Delay(TimeSpan.FromSeconds(30));
}

async Task<string> UploadAsync(string path)
{
    OpenAIFile file = await files.UploadFileAsync(path, FileUploadPurpose.FineTune);

    // Azure checks the file first, and refuses a training on a file that is not ready.
    while (file.GetAzureFileStatus() is "pending" or "running")
    {
        await Task.Delay(TimeSpan.FromSeconds(2));
        file = await files.GetFileAsync(file.Id);
    }

    return file.Id;
}
