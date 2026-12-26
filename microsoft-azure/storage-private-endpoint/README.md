# Reach a closed storage account through a private endpoint

Publishes two HTTP functions that write and read the files of a storage account closed to the internet, through a private endpoint. Your computer gets a refusal, even with the right role.

- **Time:** 10 minutes
- **Cost:** less than 1 cent
- **Guide:** [A storage account closed to the internet, read by Azure Functions in .NET through a private endpoint](https://www.extranetsrl.it/en/blog/azure-storage-endpoint-privato-dotnet/)

You need an Azure subscription where you can assign roles (an Owner can), the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) and the [.NET 10 SDK](https://dotnet.microsoft.com/download) or later. Sign in with `az login`.

## Run it

```bash
git clone https://github.com/Laurianti/clone-and-run.git
cd clone-and-run
dotnet run start.cs storage-private-endpoint
```

The last command waits for Enter, then creates the resources and runs the program. When you press Enter again, it deletes everything. It uses the commands below: you can also copy them one at a time from this folder, in Bash or in PowerShell 7.

## 1. Create the resources

```bash
az provider register --namespace Microsoft.App --wait
az group create --name rg-clone-storage-private-endpoint --location swedencentral
az deployment group create --resource-group rg-clone-storage-private-endpoint --template-file main.bicep
```

The first command registers the provider `Microsoft.App` in your subscription: Azure Functions needs it to enter a virtual network.

## 2. Read the storage from your computer

```bash
dotnet run --project dotnet/DirectRead -- $(az deployment group show --resource-group rg-clone-storage-private-endpoint --name main --query properties.outputs.storageAddress.value --output tsv)
```

```text
refused: 403 AuthorizationFailure
```

You have the role that reads the files, but the request comes from the internet.

## 3. Publish the functions

```bash
dotnet publish dotnet/NotesApi --configuration Release
az functionapp deployment source config-zip --resource-group rg-clone-storage-private-endpoint --name $(az deployment group show --resource-group rg-clone-storage-private-endpoint --name main --query properties.outputs.app.value --output tsv) --src dotnet/NotesApi/bin/notes.zip
```

A new role can take a few minutes to work. If the second command fails with `BlobUploadFailedException`, wait a minute and run it again.

## 4. Write and read through the functions

The functions ask for their own key. Each command reads it from Azure and sends it in the `x-functions-key` header:

```bash
curl --silent --show-error --fail --write-out "\n" --header "x-functions-key: $(az functionapp keys list --resource-group rg-clone-storage-private-endpoint --name $(az deployment group show --resource-group rg-clone-storage-private-endpoint --name main --query properties.outputs.app.value --output tsv) --query functionKeys.default --output tsv)" --header "Content-Type: text/plain" --data "Written through the private endpoint" "$(az deployment group show --resource-group rg-clone-storage-private-endpoint --name main --query properties.outputs.address.value --output tsv)/first.txt"
curl --silent --show-error --fail --write-out "\n" --header "x-functions-key: $(az functionapp keys list --resource-group rg-clone-storage-private-endpoint --name $(az deployment group show --resource-group rg-clone-storage-private-endpoint --name main --query properties.outputs.app.value --output tsv) --query functionKeys.default --output tsv)" "$(az deployment group show --resource-group rg-clone-storage-private-endpoint --name main --query properties.outputs.address.value --output tsv)"
```

```text
{"name":"first.txt"}
{"host":"stnotes...blob.core.windows.net","addresses":["10.0.0.4"],"notes":["first.txt"]}
```

## 5. Delete everything

```bash
az group delete --name rg-clone-storage-private-endpoint --yes
```

Azure adds a free [Network Watcher](https://learn.microsoft.com/azure/network-watcher/network-watcher-overview) to every region where you create a network, in the group `NetworkWatcherRG`. It stays there after this command.

## How it works

- Inside the network, a private DNS zone leads the name of the storage account to `10.0.0.4`, the private endpoint. Outside, the same name leads to a public address, and there the storage refuses.
- `AuthorizationFailure` is the refusal of the network. [main.bicep](main.bicep) gives you the same role that the functions have, so a missing role is not the reason.
- The code of the functions is in a second storage account, open to the internet, because publishing writes there from outside the network. The notes are never there.
- `dotnet publish` also writes `bin/notes.zip`, the package for Azure. A target in [NotesApi.csproj](dotnet/NotesApi/NotesApi.csproj) does it.
