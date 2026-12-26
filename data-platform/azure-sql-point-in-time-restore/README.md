# Restore an Azure SQL database to one minute earlier

Writes one order a second to an Azure SQL database, drops the table by mistake and takes the database back to one minute earlier. You see how long it takes and which orders are lost.

- **Time:** 20 minutes, mostly waiting
- **Cost:** about 8 cents
- **Guide:** [Azure SQL one minute back: restoring after a table dropped by mistake, tested from .NET](https://www.extranetsrl.it/en/blog/azure-sql-ripristino-dotnet/)

You need an Azure subscription, the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) and the [.NET 10 SDK](https://dotnet.microsoft.com/download) or later. Sign in with `az login`.

## Run it

```bash
git clone https://github.com/Laurianti/clone-and-run.git
cd clone-and-run
dotnet run start.cs azure-sql-point-in-time-restore
```

The last command waits for Enter, then creates the resources and runs the program. When you press Enter again, it deletes everything. It uses the commands below: you can also copy them one at a time from this folder, in Bash or in PowerShell 7.

## 1. Create the resources

```bash
az group create --name rg-clone-sql-restore --location westeurope
az deployment group create --resource-group rg-clone-sql-restore --template-file main.bicep --parameters clientIp=$(curl -s https://api.ipify.org)
```

`curl` asks api.ipify.org for the public address of your computer: the firewall of the server lets in that address only.

Some regions do not accept new SQL servers from every subscription. If you get `RegionDoesNotAllowProvisioning`, delete the group, change the region in the first command and start again.

## 2. Run the program

```bash
dotnet run --project dotnet -- $(az deployment group show --resource-group rg-clone-sql-restore --name main --query properties.outputs.database.value --output tsv)
```

It goes on by itself for about eight minutes. The times are in UTC:

```text
15:34:46 order 1 written
15:35:49 order 60 written
15:36:46 table dbo.Orders dropped by mistake
15:36:46 restoring the database as it was at 15:35:46
15:36:46 order 114 refused: Invalid object name 'dbo.Orders'.
15:40:45 restored in 4.0 minutes, swapping the names
15:40:47 order 114 refused: Login failed for user '<token-identified principal>'.
15:41:03 order 114 written
15:41:06 orders is now the restored database
15:41:09 order 120 written
in the database: orders 1-57, written 15:34:46-15:35:46
in the database: orders 114-145, written 15:41:03-15:41:35
```

Orders 58 to 113 are lost: they were written after the moment chosen for the restore. Order 114 waited more than four minutes and then got in, because the program that writes keeps trying.

The program works once. To see it again, delete the group and start from step 1.

## 3. Delete everything

```bash
az group delete --name rg-clone-sql-restore --yes
```

## How it works

- [main.bicep](main.bicep) creates a Hyperscale database, which can be restored as soon as it exists. With the other tiers you wait for the first backup, and that can take half an hour or more.
- A restore does not touch the damaged database: it creates a new one next to it. [Program.cs](dotnet/Program.cs) asks for it with `PointInTimeRestore`, the database to start from and the moment.
- The program then swaps the names with `ALTER DATABASE ... MODIFY NAME`. Whoever writes to `orders` finds the restored database with the same connection string. For a few seconds no database has that name, and this is the second error in the output.
- `HighAvailabilityReplicaCount = 0` keeps the cost down: a restored Hyperscale database gets one more replica by default, and you pay for it.
