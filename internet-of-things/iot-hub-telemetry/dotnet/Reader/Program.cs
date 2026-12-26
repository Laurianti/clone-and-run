using System.Text.Json;
using Azure;
using Azure.Core;
using Azure.Identity;
using Azure.Messaging.EventHubs.Consumer;
using Azure.ResourceManager;
using Azure.ResourceManager.IotHub;

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: dotnet run --project dotnet/Reader -- <address of the hub>");
    return 1;
}

IotHubDescriptionResource hub = await new ArmClient(new DefaultAzureCredential())
    .GetIotHubDescriptionResource(new ResourceIdentifier(new Uri(args[0]).AbsolutePath))
    .GetAsync();

// the built-in endpoint accepts keys only: the program asks for one and keeps it in memory
var endpoint = hub.Data.Properties.EventHubEndpoints["events"];
var service = (await hub.GetKeysForKeyNameAsync("service")).Value;

await using EventHubConsumerClient reader = new(
    EventHubConsumerClient.DefaultConsumerGroupName,
    new Uri(endpoint.Endpoint).Host,
    endpoint.EventHubCompatibleName,
    new AzureNamedKeyCredential(service.KeyName, service.PrimaryKey));

Console.WriteLine("Reading the hub's built-in endpoint.\n");

await foreach (PartitionEvent item in reader.ReadEventsAsync(
    startReadingAtEarliestEvent: true,
    new ReadEventOptions { MaximumWaitTime = TimeSpan.FromSeconds(10) }))
{
    if (item.Data is null)
        break; // nothing new for ten seconds

    string device = item.Data.SystemProperties["iothub-connection-device-id"].ToString()!;
    JsonElement message = JsonDocument.Parse(item.Data.EventBody).RootElement;
    double temperature = message.GetProperty("temperature").GetDouble();
    double humidity = message.GetProperty("humidity").GetDouble();

    Console.WriteLine($"{device}  {temperature:F1} C  {humidity:F1} %");
}

Console.WriteLine("\nNo more messages.");
return 0;
