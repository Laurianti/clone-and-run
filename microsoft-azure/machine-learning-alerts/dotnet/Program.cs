using System.Net.Http.Headers;
using System.Net.Http.Json;
using Azure.Core;
using Azure.Identity;
using Azure.Monitor.Query.Logs;
using Azure.Monitor.Query.Logs.Models;
using Azure.ResourceManager;
using Azure.ResourceManager.AlertsManagement;
using Azure.ResourceManager.AlertsManagement.Models;
using Azure.ResourceManager.Resources;

if (args.Length != 4)
{
    Console.Error.WriteLine("Usage: dotnet run --project dotnet -- <scoring-uri> <log-workspace-id> <subscription-id> <resource-group>");
    return 1;
}

string scoringUri = args[0];
string logWorkspaceId = args[1];
string subscriptionId = args[2];
string resourceGroup = args[3];

DefaultAzureCredential credential = new();
AccessToken token = await credential.GetTokenAsync(new TokenRequestContext(["https://ml.azure.com/.default"]));
using HttpClient http = new();
http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);

Console.WriteLine("Two clients call the model, one request a second each, until the alert fires");
DateTimeOffset start = DateTimeOffset.UtcNow;
using CancellationTokenSource stop = new();
Task<int> correctClient = SendAsync("correct client", broken: false);
Task<int> brokenClient = SendAsync("broken client", broken: true);

DateTimeOffset fired = await WaitForAlertAsync();
Console.WriteLine($"The alert fired after {(fired - start).TotalMinutes:0} minutes");
stop.Cancel();
int errors = (await Task.WhenAll(correctClient, brokenClient)).Sum();

Console.WriteLine("Looking for the cause in the logs of the endpoint");
IReadOnlyList<LogsTableRow> causes = [];
DateTimeOffset limit = DateTimeOffset.UtcNow.AddMinutes(10); // the logs take a few minutes to arrive
while (causes.Sum(c => c.GetInt64("Count")) < errors && DateTimeOffset.UtcNow < limit)
{
    await Task.Delay(TimeSpan.FromSeconds(15));
    causes = await QueryAsync("""
        AmlOnlineEndpointConsoleLog
        | where Message has "missing inputs" and Message startswith "mlflow.exceptions"
        | summarize Count = count() by Message
        """);
}

foreach (LogsTableRow cause in causes)
{
    Console.WriteLine($"  {cause["Count"]} times: {cause["Message"]}");
}

return 0;

// one request a second; the result is the number of errors
async Task<int> SendAsync(string client, bool broken)
{
    // a broken client sends three measures instead of four
    string[] columns = broken
        ? ["sepal_length", "sepal_width", "petal_length"]
        : ["sepal_length", "sepal_width", "petal_length", "petal_width"];
    double[] flower = broken ? [6.0, 2.9, 4.5] : [6.0, 2.9, 4.5, 1.5];

    var body = new { input_data = new { columns, index = new[] { 0 }, data = new[] { flower } } };

    Dictionary<int, int> count = [];
    Dictionary<int, string> lastBody = [];
    while (!stop.IsCancellationRequested)
    {
        using HttpResponseMessage response = await http.PostAsJsonAsync(scoringUri, body);
        int code = (int)response.StatusCode;
        count[code] = count.GetValueOrDefault(code) + 1;
        lastBody[code] = await response.Content.ReadAsStringAsync();
        await Task.Delay(1000);
    }

    foreach (int code in count.Keys.Order())
    {
        Console.WriteLine($"  {client}: {count[code]} responses with code {code}, last: {lastBody[code]}");
    }

    return count.Where(c => c.Key >= 400).Sum(c => c.Value);
}

async Task<DateTimeOffset> WaitForAlertAsync()
{
    SubscriptionResource subscription = new ArmClient(credential).GetSubscriptionResource(
        SubscriptionResource.CreateResourceIdentifier(subscriptionId));
    ServiceAlertCollectionGetAllOptions filter = new()
    {
        TargetResourceGroup = resourceGroup,
        MonitorCondition = MonitorCondition.Fired,
    };
    while (true)
    {
        await foreach (ServiceAlertResource alert in subscription.GetServiceAlerts().GetAllAsync(filter))
        {
            return alert.Data.Properties.Essentials.StartOn!.Value;
        }

        await Task.Delay(TimeSpan.FromSeconds(15));
    }
}

async Task<IReadOnlyList<LogsTableRow>> QueryAsync(string query) =>
    (await new LogsQueryClient(credential).QueryWorkspaceAsync(logWorkspaceId, query, new LogsQueryTimeRange(start, DateTimeOffset.UtcNow))).Value.Table.Rows;
