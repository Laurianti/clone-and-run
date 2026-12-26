# Use Azure SQL without a password

Creates an Azure SQL database on the free tier, then writes a table and reads it back from a console application. You sign in with Microsoft Entra ID, so there is no password in the connection string.

- **Time:** 6 minutes
- **Cost:** nothing
- **Guide:** [An Azure SQL database read from .NET, with no password](https://www.extranetsrl.it/en/blog/azure-sql-database-dotnet/)

You need an Azure subscription, the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) and the [.NET 10 SDK](https://dotnet.microsoft.com/download) or later. Sign in with `az login`.

## Run it

```bash
git clone https://github.com/Laurianti/clone-and-run.git
cd clone-and-run
dotnet run start.cs azure-sql-passwordless
```

The last command waits for Enter, then creates the resources and runs the program. When you press Enter again, it deletes everything. It uses the commands below: you can also copy them one at a time from this folder, in Bash or in PowerShell 7.

## 1. Create the resources

```bash
az group create --name rg-clone-azure-sql --location italynorth
az deployment group create --resource-group rg-clone-azure-sql --template-file main.bicep --parameters clientIp=$(curl -s https://api.ipify.org)
```

`curl` asks api.ipify.org for the public address of your computer: the firewall of the server lets in that address only.

Some regions do not accept new SQL servers from every subscription. If you get `RegionDoesNotAllowProvisioning`, delete the group, change the region in the first command and start again.

All the free databases of a subscription are in one region. If you already have one, use its region, or Azure answers `InternalServerError`. The same happens for about ten minutes after you delete it.

## 2. Run the program

```bash
dotnet run --project dotnet -- $(az deployment group show --resource-group rg-clone-azure-sql --name main --query properties.outputs.server.value --output tsv)
```

It creates a table, writes three rows and reads them back:

```text
Connected in 7820 ms to shop.

2  Monitor          199.00 EUR
1  Keyboard          49.90 EUR
3  Network cable      7.50 EUR

All of it in 8222 ms.
```

## 3. Delete everything

```bash
az group delete --name rg-clone-azure-sql --yes
```

## How it works

- [main.bicep](main.bicep) creates the server and the database. The administrator of the server is whoever runs the deployment.
- `azureADOnlyAuthentication: true` turns the passwords off. The only way in is a Microsoft Entra ID sign-in.
- `Authentication=Active Directory Default`, in the connection string of [Program.cs](dotnet/Program.cs), tells the driver to look for a sign-in on the machine. Here it finds the one of the Azure CLI.
- `useFreeLimit: true` puts the database on the free tier: 100,000 vCore seconds and 32 GB a month for each database, up to ten databases in a subscription.
