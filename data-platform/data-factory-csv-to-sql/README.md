# Load CSV files into Azure SQL with Data Factory

Uploads CSV files of orders to a storage account: Azure Data Factory copies each one into a SQL table as soon as it arrives. A corrected file updates the orders without duplicates, and a file with a wrong row stays out.

- **Time:** 10 minutes
- **Cost:** about 7 cents
- **Guide:** [A CSV file that loads itself into a SQL table, with Azure Data Factory and .NET](https://www.extranetsrl.it/en/blog/azure-data-factory-csv-sql-dotnet/)

You need an Azure subscription where you can assign roles (an Owner can), the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) and the [.NET 10 SDK](https://dotnet.microsoft.com/download) or later. Sign in with `az login`.

## Run it

```bash
git clone https://github.com/Laurianti/clone-and-run.git
cd clone-and-run
dotnet run start.cs data-factory-csv-to-sql
```

The last command waits for Enter, then creates the resources and runs the program. When you press Enter again, it deletes everything. It uses the commands below: you can also copy them one at a time from this folder, in Bash or in PowerShell 7.

## 1. Create the resources

```bash
az provider register --namespace Microsoft.EventGrid --wait
az group create --name rg-clone-csv-to-sql --location westeurope
az deployment group create --resource-group rg-clone-csv-to-sql --template-file main.bicep --parameters clientIp=$(curl -s https://api.ipify.org)
```

The first command enables Event Grid in your subscription: it is the service that tells Data Factory about new files. `curl` asks api.ipify.org for the public address of your computer, and the firewall of the SQL server lets it in.

Some regions do not accept new SQL servers from every subscription. If you get `RegionDoesNotAllowProvisioning`, delete the group, change the region in the second command and start again.

## 2. Prepare the table and start the trigger

```bash
dotnet run --project dotnet -- setup $(az deployment group show --resource-group rg-clone-csv-to-sql --name main --query properties.outputs.factory.value --output tsv)
```

```text
15:39:45 table dbo.Orders ready, Data Factory can read and write
15:40:02 trigger started: from now on every new .csv file is copied
```

## 3. Send a file

```bash
dotnet run --project dotnet -- send $(az deployment group show --resource-group rg-clone-csv-to-sql --name main --query properties.outputs.factory.value --output tsv) data/orders.csv
```

The program only uploads the file and waits. The copy is the work of Data Factory:

```text
15:40:24 orders.csv uploaded
15:40:54 copy Succeeded, 29 s after the upload
in the table: orders 1-5, 5 rows, total 566.40, loaded at 15:40:49
```

A new role can take a few minutes to work. If you get error 403, wait a minute and run the program again.

## 4. Send a corrected file

In [orders-corrected.csv](data/orders-corrected.csv) order 2 has a new amount.

```bash
dotnet run --project dotnet -- send $(az deployment group show --resource-group rg-clone-csv-to-sql --name main --query properties.outputs.factory.value --output tsv) data/orders-corrected.csv
```

The orders are still five, with a new total:

```text
15:41:15 orders-corrected.csv uploaded
15:41:40 copy Succeeded, 25 s after the upload
in the table: orders 1-5, 5 rows, total 548.40, loaded at 15:40:49
```

## 5. Send a file with a wrong row

In [orders-wrong.csv](data/orders-wrong.csv) the amount of order 7 is `n/a`.

```bash
dotnet run --project dotnet -- send $(az deployment group show --resource-group rg-clone-csv-to-sql --name main --query properties.outputs.factory.value --output tsv) data/orders-wrong.csv
```

The copy fails and no order of the file gets in, not even the right ones. The error is long, and this is the part that counts:

```text
15:41:57 orders-wrong.csv uploaded
15:42:24 copy Failed, 27 s after the upload
Operation on target copy failed: ... Message=The given value 'n/a' of type String from the data source cannot be converted to type decimal for Column 2 [Amount]. ...
in the table: orders 1-5, 5 rows, total 548.40, loaded at 15:40:49
```

## 6. Delete everything

```bash
az group delete --name rg-clone-csv-to-sql --yes
```

## How it works

- [main.bicep](main.bicep) creates the storage account, the database and the Data Factory with its connections, the pipeline and the trigger. A new trigger is stopped and Bicep cannot start it: [Program.cs](dotnet/Program.cs) does it.
- Data Factory signs in with its own identity, so there are no keys and no passwords. Bicep gives it a role on the storage account. Inside the database only an administrator can let it in, so the program does it for you with `CREATE USER ... FROM EXTERNAL PROVIDER`.
- Data Factory has no fixed address. The firewall rule `0.0.0.0` lets in everything that runs in Azure, and whoever comes in still has to sign in.
- `writeBehavior: 'upsert'` loads the file into a temporary table first, then updates or adds the orders by number. This is why a corrected order is not added twice, and a wrong row keeps the whole file out.
