# Failover between two regions with Front Door

Runs the same C# API in West Europe and in North Europe, behind Azure Front Door. A program stops the main region, shows how long the other one takes to answer, then starts the main region again.

- **Time:** 1 hour, mostly waiting
- **Cost:** about 15 cents
- **Guide:** [Failover between two regions with Front Door and Container Apps, tested from .NET](https://www.extranetsrl.it/en/blog/azure-front-door-failover-dotnet/)

You need an Azure subscription where you can assign roles (an Owner can), the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) and the [.NET 10 SDK](https://dotnet.microsoft.com/download) or later. Sign in with `az login`.

Azure builds the image, with `az acr build`. Microsoft has [paused this command](https://learn.microsoft.com/azure/container-registry/container-registry-tasks-overview) on subscriptions with free credits.

## Run it

```bash
git clone https://github.com/Laurianti/clone-and-run.git
cd clone-and-run
dotnet run start.cs front-door-failover
```

The last command waits for Enter, then creates the resources and runs the program. When you press Enter again, it deletes everything. It uses the commands below: you can also copy them one at a time from this folder, in Bash or in PowerShell 7.

## 1. Create the resources

```bash
az group create --name rg-clone-front-door --location westeurope
az deployment group create --resource-group rg-clone-front-door --template-file registry.bicep
az acr build --registry $(az deployment group show --resource-group rg-clone-front-door --name registry --query properties.outputs.registry.value --output tsv) --image regions-api:1 dotnet/RegionsApi
az deployment group create --resource-group rg-clone-front-door --template-file main.bicep
```

## 2. Run the program

```bash
dotnet run --project dotnet/WatchRegion -- $(az deployment group show --resource-group rg-clone-front-door --name main --query properties.outputs.address.value --output tsv) $(az deployment group show --resource-group rg-clone-front-door --name main --query properties.outputs.mainApp.value --output tsv)
```

Front Door can take half an hour to publish a new address. Until then it answers with error 404, and the program waits:

```text
17:16:49 == waiting for Front Door, which can take half an hour
17:16:49 error: Response status code does not indicate success: 404 (Not Found).
17:33:57 West Europe
17:35:00 == stopping the app in West Europe
17:35:07 error: Response status code does not indicate success: 404 (Not Found).
17:35:28 North Europe
17:36:31 == starting the app in West Europe again
17:37:08 West Europe
```

The failover lasts from the first error to the first answer from North Europe: here 21 seconds. Before that, Azure can need a couple of minutes to stop the app.

## 3. Delete everything

```bash
az group delete --name rg-clone-front-door --yes
```

The command takes about 25 minutes, because Azure is slow to delete a Container Apps environment.

## How it works

- Front Door asks each app for `/health` every 10 seconds. An app is healthy when at least 3 of the last 4 answers are good. The requests go to the healthy app with the lowest `priority`, so they come back to West Europe by themselves.
- Until Front Door notices, the requests still go to the app that has stopped, and fail. A client must try again.
- Every Front Door server checks the apps on its own. For a few minutes after a change, new connections can still reach the other region.
- There are two Bicep files because the image must be in the registry before the apps start. [registry.bicep](registry.bicep) creates the registry and the identity that reads the image, [main.bicep](main.bicep) the rest.
