# Cosmos DB without keys behind Azure Functions

Publishes two HTTP functions: one writes a ticket in Azure Cosmos DB, the other reads the tickets of a category. The functions reach the data with their managed identity, and the keys of the Cosmos DB account are turned off.

- **Time:** 25 minutes, mostly waiting
- **Cost:** less than 1 cent
- **Guide:** [Cosmos DB without keys behind Azure Functions, from .NET](https://www.extranetsrl.it/en/blog/azure-functions-cosmos-db-senza-chiavi/)

You need an Azure subscription where you can assign roles (an Owner can), the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) and the [.NET 10 SDK](https://dotnet.microsoft.com/download) or later. Sign in with `az login`.

## Run it

```bash
git clone https://github.com/Laurianti/clone-and-run.git
cd clone-and-run
dotnet run start.cs cosmos-db-keyless-functions
```

The last command waits for Enter, then creates the resources and runs the program. When you press Enter again, it deletes everything. It uses the commands below: you can also copy them one at a time from this folder, in Bash or in PowerShell 7.

## 1. Create the resources

```bash
az group create --name rg-clone-cosmos-db-keyless-functions --location swedencentral
az deployment group create --resource-group rg-clone-cosmos-db-keyless-functions --template-file main.bicep
```

## 2. Publish the functions

```bash
dotnet publish dotnet --configuration Release
az functionapp deployment source config-zip --resource-group rg-clone-cosmos-db-keyless-functions --name $(az deployment group show --resource-group rg-clone-cosmos-db-keyless-functions --name main --query properties.outputs.app.value --output tsv) --src dotnet/bin/tickets.zip
```

A new role can take a few minutes to work. If the second command fails with `BlobUploadFailedException`, wait a minute and run it again.

## 3. Write a ticket and read it back

The functions ask for their own key. Each command reads it from Azure and sends it in the `x-functions-key` header:

```bash
curl --silent --show-error --fail --write-out "\n" --header "x-functions-key: $(az functionapp keys list --resource-group rg-clone-cosmos-db-keyless-functions --name $(az deployment group show --resource-group rg-clone-cosmos-db-keyless-functions --name main --query properties.outputs.app.value --output tsv) --query functionKeys.default --output tsv)" --header "Content-Type: application/json" --data "@ticket.json" "$(az deployment group show --resource-group rg-clone-cosmos-db-keyless-functions --name main --query properties.outputs.address.value --output tsv)"
curl --silent --show-error --fail --write-out "\n" --header "x-functions-key: $(az functionapp keys list --resource-group rg-clone-cosmos-db-keyless-functions --name $(az deployment group show --resource-group rg-clone-cosmos-db-keyless-functions --name main --query properties.outputs.app.value --output tsv) --query functionKeys.default --output tsv)" "$(az deployment group show --resource-group rg-clone-cosmos-db-keyless-functions --name main --query properties.outputs.address.value --output tsv)/network"
```

```text
{"id":"babc0937-...","category":"network","title":"Wi-Fi slow in meeting room 2","createdAt":"2026-12-26T15:28:01.8380906Z"}
[{"id":"babc0937-...","category":"network","title":"Wi-Fi slow in meeting room 2","createdAt":"2026-12-26T15:28:01.8380906Z"}]
```

## 4. Delete everything

```bash
az group delete --name rg-clone-cosmos-db-keyless-functions --yes
```

It takes about 15 minutes.

## How it works

- `disableLocalAuth: true` in [main.bicep](main.bicep) turns the keys of the Cosmos DB account off. The only way in is a Microsoft Entra ID sign-in.
- The setting `CosmosDb__accountEndpoint` holds an address and no key. For this reason the Cosmos DB bindings in [Tickets.cs](dotnet/Tickets.cs) sign in with the managed identity of the functions.
- The role that reads and writes the data belongs to Cosmos DB, not to Azure. You do not see it in **Access control (IAM)**: `sqlRoleAssignments` in [main.bicep](main.bicep) gives it.
- `dotnet publish` also writes `bin/tickets.zip`, the package for Azure. A target in [CosmosDbKeylessFunctions.csproj](dotnet/CosmosDbKeylessFunctions.csproj) does it.
