using System.Collections.Concurrent;
using Azure.Identity;
using Azure.Messaging.EventHubs;
using Azure.Messaging.EventHubs.Processor;
using Azure.Storage.Blobs;

static class Reader
{
    // reads the orders until a line arrives on the standard input
    public static async Task Run(string hub, string storage, string name)
    {
        var credential = new DefaultAzureCredential();
        var checkpoints = new BlobContainerClient(new Uri($"https://{storage}.blob.core.windows.net/checkpoints"), credential);
        var options = new EventProcessorClientOptions { Identifier = name };
        var processor = new EventProcessorClient(checkpoints, "billing", $"{hub}.servicebus.windows.net", "orders", credential, options);
        var last = new ConcurrentDictionary<string, ProcessEventArgs>();
        var handled = new ConcurrentDictionary<string, int>();

        processor.PartitionInitializingAsync += e =>
        {
            Tell($"takes partition {e.PartitionId}");
            return Task.CompletedTask;
        };
        processor.PartitionClosingAsync += async e =>
        {
            // clean stop: save the position of the last order handled in the partition
            if (last.TryRemove(e.PartitionId, out var lastEvent) && e.Reason == ProcessingStoppedReason.Shutdown)
                await lastEvent.UpdateCheckpointAsync();
            Tell($"leaves partition {e.PartitionId} ({e.Reason})");
        };
        processor.ProcessEventAsync += async e =>
        {
            var order = e.Data.EventBody.ToObjectFromJson<Order>()!;
            Console.WriteLine($"order {order.Id} {order.Customer} {e.Partition.PartitionId}");
            last[e.Partition.PartitionId] = e;
            // a checkpoint every 50 orders of the partition
            if (handled.AddOrUpdate(e.Partition.PartitionId, 1, (_, n) => n + 1) % 50 == 0)
                await e.UpdateCheckpointAsync();
        };
        processor.ProcessErrorAsync += e =>
        {
            Tell($"error: {e.Exception.Message}");
            return Task.CompletedTask;
        };

        await processor.StartProcessingAsync();
        await Task.Run(Console.ReadLine);
        await processor.StopProcessingAsync();

        void Tell(string text) => Console.WriteLine($"{DateTime.Now:HH:mm:ss} {name} {text}");
    }
}
