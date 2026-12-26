using System.Collections.Concurrent;
using System.Diagnostics;
using Azure.Identity;
using Azure.Messaging.EventHubs;
using Azure.Messaging.EventHubs.Producer;

if (args.Length < 2)
{
    Console.Error.WriteLine("Usage: dotnet run --project dotnet -- <Event Hubs namespace> <storage account>");
    return 1;
}

// each reader is this same program, started again with a name
if (args is [var hub, var storage, var reader])
{
    await Reader.Run(hub, storage, reader);
    return 0;
}

var handled = new ConcurrentDictionary<string, int>(); // order, times
var customers = new ConcurrentDictionary<string, string>(); // customer, partition
string run = DateTime.Now.ToString("HHmmss"); // the orders of an earlier run do not count
int sent = 0, again = 0;
bool stop = false;
var quiet = new Stopwatch(); // the time since a reader last took or left a partition

await using var producer = new EventHubProducerClient($"{args[0]}.servicebus.windows.net", "orders", new DefaultAzureCredential());
await Send();
var sending = Task.Run(async () =>
{
    while (!stop)
    {
        await Task.Delay(1000);
        await Send();
    }
});

Tell("A starts");
var a = StartReader("A");
await Settle(a);

Tell("B starts");
var b = StartReader("B");
await Settle(b);

Tell("B stops cleanly");
b.StandardInput.WriteLine();
await Settle(a);

Tell("B starts again");
b = StartReader("B");
await Settle(b);

Tell("A is killed");
a.Kill();
await Settle(b);

stop = true;
await sending;
await Task.Delay(5000); // the last orders are on their way
b.StandardInput.WriteLine();
await b.WaitForExitAsync();

Console.WriteLine($"sent {sent}, never handled {sent - handled.Count}, handled again {Again()}");
foreach (var partition in customers.GroupBy(c => c.Value, c => c.Key).OrderBy(p => p.Key))
    Console.WriteLine($"partition {partition.Key}: {string.Join(", ", partition.Order())}");
return 0;

void Tell(string step)
{
    Console.WriteLine($"{DateTime.Now:HH:mm:ss} == {step}");
    quiet.Reset();
}

int Again() => handled.Values.Sum() - handled.Count;

// 5 orders for each of the 8 customers
async Task Send()
{
    for (int c = 1; c <= 8; c++)
    {
        // same partition key, same partition: the orders of a customer stay in order
        string customer = $"customer-{c}";
        using EventDataBatch batch = await producer.CreateBatchAsync(new CreateBatchOptions { PartitionKey = customer });
        for (int k = 0; k < 5; k++)
            batch.TryAdd(new EventData(BinaryData.FromObjectAsJson(new Order($"{run}-{++sent}", customer))));
        await producer.SendAsync(batch);
    }
}

Process StartReader(string name)
{
    var process = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, [args[0], args[1], name])
    {
        RedirectStandardInput = true,
        RedirectStandardOutput = true,
    })!;
    process.OutputDataReceived += (_, e) =>
    {
        switch (e.Data?.Split(' '))
        {
            case ["order", var id, var customer, var partition]:
                if (id.StartsWith(run))
                    handled.AddOrUpdate(id, 1, (_, times) => times + 1);
                customers[customer] = partition;
                break;
            case not null:
                Console.WriteLine(e.Data);
                quiet.Restart();
                break;
        }
    };
    process.BeginOutputReadLine();
    return process;
}

// the readers check who has which partition every 30 seconds: a step ends when nothing has changed for longer
async Task Settle(Process process)
{
    while (quiet.Elapsed < TimeSpan.FromSeconds(35))
    {
        if (process.HasExited)
            throw new InvalidOperationException("the reader has stopped");
        await Task.Delay(500);
    }
    Console.WriteLine($"         orders handled again: {Again() - again}");
    again = Again();
}

record Order(string Id, string Customer);
