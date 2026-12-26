using System.Text;
using System.Text.Json;
using Azure.Identity;
using Microsoft.Azure.Devices;
using Microsoft.Azure.Devices.Client;
using Message = Microsoft.Azure.Devices.Client.Message;

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: dotnet run --project dotnet/Device -- <host name of the hub>");
    return 1;
}

const string deviceId = "raspberry-01";
string hub = args[0];

// register the device: the hub generates its key, which stays in memory
using RegistryManager registry = RegistryManager.Create(hub, new DefaultAzureCredential());
Device device = await registry.GetDeviceAsync(deviceId) ?? await registry.AddDeviceAsync(new Device(deviceId));
Console.WriteLine($"{deviceId} is registered on the hub.\n");

// from here on the program is the device: it signs in with its own key
await using DeviceClient client = DeviceClient.Create(
    hub, new DeviceAuthenticationWithRegistrySymmetricKey(deviceId, device.Authentication.SymmetricKey.PrimaryKey));

for (int n = 1; n <= 10; n++)
{
    double temperature = 20 + Random.Shared.NextDouble() * 15;
    double humidity = 60 + Random.Shared.NextDouble() * 20;

    using Message message = new(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { temperature, humidity })));
    await client.SendEventAsync(message);
    Console.WriteLine($"message {n,2} sent  {temperature:F1} C  {humidity:F1} %");

    await Task.Delay(TimeSpan.FromSeconds(2));
}

return 0;
