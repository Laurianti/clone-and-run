# Trace every call to a model

An ASP.NET Core API calls a small model on Azure Machine Learning and sends traces and metrics to Application Insights with OpenTelemetry. Two clients call the API, one of them with broken requests. Then the program reads from Application Insights how long the calls took, how many failed and what the model predicted.

- **Time:** 50 minutes, mostly waiting
- **Cost:** about 20 cents
- **Guide:** [Observability of a model on Azure Machine Learning with OpenTelemetry and .NET](https://www.extranetsrl.it/en/blog/azure-ml-osservabilita/)

You need an Azure subscription where you can assign roles (an Owner can), the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) and the [.NET 10 SDK](https://dotnet.microsoft.com/download) or later. On Windows the Azure CLI must be [the 64-bit one](https://learn.microsoft.com/cli/azure/install-azure-cli-windows#migrate-to-64-bit-azure-cli): the 32-bit one cannot install the `ml` extension. The example uses up to 8 cores of your Azure Machine Learning quota for a `Standard_E2s_v3` machine, and 4 more while Azure builds the image of the model. Sign in with `az login`.

## Run it

```bash
git clone https://github.com/Laurianti/clone-and-run.git
cd clone-and-run
dotnet run start.cs machine-learning-tracing
```

The last command waits for Enter, then creates the resources and runs the program. When you press Enter again, it deletes everything. It uses the commands below: you can also copy them one at a time from this folder, in Bash or in PowerShell 7.

## 1. Create the resources

```bash
az extension add --name ml --upgrade --yes
az provider register --namespace Microsoft.Cdn --wait
az provider register --namespace Microsoft.PolicyInsights --wait
az provider register --namespace Microsoft.ApiManagement --wait
az group create --name rg-clone-ml-tracing --location westeurope
az deployment group create --resource-group rg-clone-ml-tracing --template-file main.bicep
```

The second, third and fourth commands register three providers in your subscription: the endpoints of Azure Machine Learning need them.

## 2. Deploy the model

```bash
az ml online-endpoint create --file endpoint.yml --name iris-$(az deployment group show --resource-group rg-clone-ml-tracing --name main --query properties.outputs.workspace.value --output tsv) --resource-group rg-clone-ml-tracing --workspace-name $(az deployment group show --resource-group rg-clone-ml-tracing --name main --query properties.outputs.workspace.value --output tsv)
az ml online-deployment create --file deployment.yml --all-traffic --endpoint-name iris-$(az deployment group show --resource-group rg-clone-ml-tracing --name main --query properties.outputs.workspace.value --output tsv) --resource-group rg-clone-ml-tracing --workspace-name $(az deployment group show --resource-group rg-clone-ml-tracing --name main --query properties.outputs.workspace.value --output tsv)
```

It takes about 20 minutes.

## 3. Run the program

```bash
dotnet run --project dotnet -- $(az ml online-endpoint show --name iris-$(az deployment group show --resource-group rg-clone-ml-tracing --name main --query properties.outputs.workspace.value --output tsv) --resource-group rg-clone-ml-tracing --workspace-name $(az deployment group show --resource-group rg-clone-ml-tracing --name main --query properties.outputs.workspace.value --output tsv) --query scoring_uri --output tsv) $(az deployment group show --resource-group rg-clone-ml-tracing --name main --query properties.outputs.connectionString.value --output tsv) $(az deployment group show --resource-group rg-clone-ml-tracing --name main --query properties.outputs.logWorkspaceId.value --output tsv)
```

```text
Two clients call the API for a minute
  correct client: setosa 19, versicolor 19, virginica 18
  broken client: 502 56
Waiting for the data to reach Application Insights
  56 requests to iris-api with code 200, 68 ms on average
  56 requests to iris-api with code 502, 72 ms on average
  56 calls to the model with code 200, 66 ms on average
  56 calls to the model with code 424, 69 ms on average
  one request end to end: 47.4 ms, of which 47.1 in the model, species versicolor
  19 predictions of setosa
  19 predictions of versicolor
  18 predictions of virginica
```

The data takes one or two minutes to arrive. In the portal, the **Application map** and the **Performance** page of Application Insights show the same numbers.

## 4. Delete everything

```bash
az group delete --name rg-clone-ml-tracing --yes
```

Azure keeps a deleted workspace for 14 days. To create this example again before then, use another group name, as `start.cs` does at every run.

## How it works

- [Program.cs](dotnet/Program.cs) is the API. `UseAzureMonitor` sends the requests it receives, the calls it makes to the model and the metrics. For each prediction the API writes the species on the request and adds one to a counter.
- The connection string says only where to send the data. The keys of Application Insights are off, and the permission comes from a role in [main.bicep](main.bicep).
- [Traffic.cs](dotnet/Traffic.cs) runs in the same process, so it turns off its own telemetry. Otherwise the calls of the clients would be counted too.
- The model in `iris-model` is ready to use: [train.py](train.py) made it.
