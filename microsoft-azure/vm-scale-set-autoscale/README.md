# A scale set that grows and shrinks with the load

Creates a scale set of Linux virtual machines behind a load balancer. A program sends requests until the set grows from 1 to 3 instances, then slows down and waits until it goes back to 1.

- **Time:** 35 minutes, mostly waiting
- **Cost:** about 15 cents
- **Guide:** [A VM scale set that grows and shrinks by itself with the load, tested from .NET](https://www.extranetsrl.it/en/blog/azure-vmss-scalabilita-automatica-dotnet/)

You need an Azure subscription, the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) and the [.NET 10 SDK](https://dotnet.microsoft.com/download) or later. Sign in with `az login`.

The three instances need 6 vCPUs of the Dsv6 family. To see how many you can use, run `az vm list-usage --location westeurope --output table` and look for `Standard Dsv6 Family vCPUs`.

## Run it

```bash
git clone https://github.com/Laurianti/clone-and-run.git
cd clone-and-run
dotnet run start.cs vm-scale-set-autoscale
```

The last command waits for Enter, then creates the resources and runs the program. When you press Enter again, it deletes everything. It uses the commands below: you can also copy them one at a time from this folder, in Bash or in PowerShell 7.

## 1. Create the resources

```bash
az group create --name rg-clone-scale-set --location westeurope
az deployment group create --resource-group rg-clone-scale-set --template-file main.bicep
```

## 2. Run the program

```bash
dotnet run --project dotnet -- $(az deployment group show --resource-group rg-clone-scale-set --name main --query properties.outputs.address.value --output tsv)
```

Every minute it prints how many answers each instance gave:

```text
Heavy load, 24 requests at a time, until there are 3 instances:
17:12 vm-7698AV 1251, errors 42
17:13 vm-7698AV 1269, errors 26
...
17:16 vm-44F1BZ 198, vm-7698AV 1264, errors 22
17:17 vm-44F1BZ 1238, vm-7698AV 1234, errors 73
...
17:22 vm-3QFBY5 985, vm-44F1BZ 1244, vm-7698AV 1230, errors 161
17:23 vm-3QFBY5 1235, vm-44F1BZ 1198, vm-7698AV 1206, errors 172
Light load, one request every 2 seconds, until there is 1 instance:
17:24 vm-3QFBY5 7, vm-44F1BZ 13, vm-7698AV 9, errors 0
...
17:31 vm-3QFBY5 14, vm-44F1BZ 15, errors 0
...
17:36 vm-3QFBY5 29, errors 0
17:37 vm-3QFBY5 28, errors 0
```

Each instance gives about 1,250 answers a minute, so the total grows with the instances. Under the heavy load some requests fail.

## 3. Delete everything

```bash
az group delete --name rg-clone-scale-set --yes
```

Azure adds a free [Network Watcher](https://learn.microsoft.com/azure/network-watcher/network-watcher-overview) to every region where you create a network, in the group `NetworkWatcherRG`. It stays there after this command.

## How it works

- [cloud-init.yaml](cloud-init.yaml) installs a small server on each instance at first boot. Every request keeps the CPU busy for about a tenth of a second, and the answer is the name of the instance.
- The rules are in [main.bicep](main.bicep). When the average CPU of the last 5 minutes is over 70% the set gets one instance more, when it is under 20% it loses one. After each change nothing else happens for 5 minutes.
- [Program.cs](dotnet/Program.cs) opens a new connection for every request. The load balancer spreads the connections, so with connections that stay open the new instances would get no work.
- The set never goes below 1 instance. You pay for that one until you delete the group.
