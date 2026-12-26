using System.Net.Http.Json;
using Azure;
using Azure.Core;
using Azure.Identity;
using Azure.ResourceManager;
using Azure.ResourceManager.AppContainers;

if (args.Length != 2)
{
    Console.Error.WriteLine("Usage: dotnet run --project dotnet/WatchRegion -- <Front Door address> <Azure address of the main app>");
    return 1;
}

using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
var mainApp = new ArmClient(new DefaultAzureCredential())
    .GetContainerAppResource(new ResourceIdentifier(new Uri(args[1]).AbsolutePath));
string? last = null;

Tell("== waiting for Front Door, which can take half an hour");
await WaitFor("West Europe");

Tell("== stopping the app in West Europe");
await mainApp.StopAsync(WaitUntil.Started);
await WaitFor("North Europe");

Tell("== starting the app in West Europe again");
await mainApp.StartAsync(WaitUntil.Started);
await WaitFor("West Europe");
return 0;

void Tell(string text) => Console.WriteLine($"{DateTime.Now:HH:mm:ss} {text}");

// calls the address every second until the region has answered for a whole minute
async Task WaitFor(string region)
{
    int seconds = 0;
    while (seconds < 60)
    {
        string now;
        try
        {
            var answer = await http.GetFromJsonAsync<Answer>(args[0]);
            now = answer!.Region;
        }
        catch (Exception e)
        {
            now = "error: " + e.Message;
        }

        // a line only when the answer changes
        if (now != last)
        {
            Tell(now);
            last = now;
        }
        seconds = now == region ? seconds + 1 : 0;
        await Task.Delay(TimeSpan.FromSeconds(1));
    }
}

record Answer(string Region, string Instance, DateTime Time);
