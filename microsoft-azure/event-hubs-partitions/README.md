# Two readers share an Event Hub

Sends orders to an Event Hub with 4 partitions and reads them with two processes that share the work. One reader stops cleanly, later the other is killed, and the program counts how many orders are handled twice.

- **Time:** 15 minutes, mostly waiting
- **Cost:** about 4 cents
- **Guide:** [An Event Hub read by two .NET programs: partitions, takeover and checkpoints](https://www.extranetsrl.it/en/blog/azure-event-hubs-partizioni-dotnet/)

You need an Azure subscription where you can assign roles (an Owner can), the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) and the [.NET 10 SDK](https://dotnet.microsoft.com/download) or later. Sign in with `az login`.

## Run it

```bash
git clone https://github.com/Laurianti/clone-and-run.git
cd clone-and-run
dotnet run start.cs event-hubs-partitions
```

The last command waits for Enter, then creates the resources and runs the program. When you press Enter again, it deletes everything. It uses the commands below: you can also copy them one at a time from this folder, in Bash or in PowerShell 7.

## 1. Create the resources

```bash
az group create --name rg-clone-event-hubs --location westeurope
az deployment group create --resource-group rg-clone-event-hubs --template-file main.bicep
```

## 2. Run the program

It sends about 30 orders a second and starts the readers, A and B, by itself:

```bash
dotnet run --project dotnet -- $(az deployment group show --resource-group rg-clone-event-hubs --name main --query properties.outputs.namespace.value --output tsv) $(az deployment group show --resource-group rg-clone-event-hubs --name main --query properties.outputs.storage.value --output tsv)
```

The numbers change at every run:

```text
16:39:59 == A starts
16:40:10 A takes partition 2
16:40:10 A takes partition 0
16:40:10 A takes partition 3
16:40:10 A takes partition 1
         orders handled again: 0
16:40:45 == B starts
16:40:58 B takes partition 1
16:40:58 B takes partition 3
16:41:10 A leaves partition 3 (OwnershipLost)
16:41:10 A leaves partition 1 (OwnershipLost)
         orders handled again: 140
16:41:46 == B stops cleanly
16:41:46 B leaves partition 3 (Shutdown)
16:41:46 B leaves partition 1 (Shutdown)
16:42:10 A takes partition 1
16:42:11 A takes partition 3
         orders handled again: 0
...
16:43:46 == A is killed
16:45:58 B takes partition 3
16:45:58 B takes partition 1
         orders handled again: 15
...
sent 12040, never handled 0, handled again 265
partition 0: customer-3, customer-8
partition 1: customer-1, customer-4, customer-5
partition 2: customer-2, customer-7
partition 3: customer-6
```

When a reader joins, a partition can change hands more than once.

A new role can take a few minutes to work. If the program stops with `Unauthorized access` or error 403, wait a minute and run it again.

## 3. Delete everything

```bash
az group delete --name rg-clone-event-hubs --yes
```

## How it works

- The customer is the partition key. All the orders of a customer go to the same partition, so they stay in order. The shares are not equal: here partition 1 has three customers and partition 3 has one.
- The readers use `EventProcessorClient` ([Reader.cs](dotnet/Reader.cs)). They write in the storage account who reads which partition, and a checkpoint: the position of the last order handled. Here they save one every 50 orders and when they stop cleanly.
- Whoever takes a partition starts from its last checkpoint. No order is lost, but some are handled twice. Your code must expect it.
- A reader that is killed cannot give its partitions back. They become free after 2 minutes, and until then their orders wait in the Event Hub.
