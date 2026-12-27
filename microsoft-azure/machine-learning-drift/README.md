# Notice when the data of a model drifts

Deploys a small model that recognizes iris flowers, saves the flowers that reach it and compares them with those of its training. Half of them have longer petals, and a monitor of Azure Machine Learning notices.

- **Time:** 1 hour and 30 minutes, mostly waiting
- **Cost:** about $3.20
- **Guide:** [Data drift of a model on Azure Machine Learning](https://www.extranetsrl.it/en/blog/azure-ml-drift/)

You need an Azure subscription where you can assign roles (an Owner can), the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) and the [.NET 10 SDK](https://dotnet.microsoft.com/download) or later. On Windows the Azure CLI must be [the 64-bit one](https://learn.microsoft.com/cli/azure/install-azure-cli-windows#migrate-to-64-bit-azure-cli): the 32-bit one cannot install the `ml` extension. The example uses 20 cores of your Azure Machine Learning quota, for five `Standard_E4s_v3` machines. Sign in with `az login`.

## Run it

```bash
git clone https://github.com/Laurianti/clone-and-run.git
cd clone-and-run
dotnet run start.cs machine-learning-drift
```

The last command waits for Enter, then creates the resources and runs the program. When you press Enter again, it deletes everything. It uses the commands below: you can also copy them one at a time from this folder, in Bash or in PowerShell 7.

## 1. Create the resources

```bash
az extension add --name ml --upgrade --yes
az provider register --namespace Microsoft.Cdn --wait
az provider register --namespace Microsoft.PolicyInsights --wait
az provider register --namespace Microsoft.ApiManagement --wait
az group create --name rg-clone-ml-drift --location northeurope
az deployment group create --resource-group rg-clone-ml-drift --template-file main.bicep
```

The second, third and fourth commands register three providers in your subscription: the endpoints of Azure Machine Learning need them.

## 2. Deploy the model

```bash
az ml online-deployment create --file deployment.yml --all-traffic --endpoint-name $(az deployment group show --resource-group rg-clone-ml-drift --name main --query properties.outputs.endpoint.value --output tsv) --resource-group rg-clone-ml-drift --workspace-name $(az deployment group show --resource-group rg-clone-ml-drift --name main --query properties.outputs.workspace.value --output tsv)
```

The deployment takes about 20 minutes: Azure builds the image that runs the model, then starts a machine.

## 3. Send the flowers

```bash
dotnet run --project dotnet/SendFlowers -- $(az deployment group show --resource-group rg-clone-ml-drift --name main --query properties.outputs.scoringUri.value --output tsv)
```

The first 300 flowers look like those of the training. The others have petals 50% longer and wider:

```text
300 flowers sent, petal factor 1
300 flowers sent, petal factor 1.5
```

The endpoint saves every request in the storage of the workspace.

## 4. Compare them with the training

```bash
az ml schedule create --file monitor.yml --resource-group rg-clone-ml-drift --workspace-name $(az deployment group show --resource-group rg-clone-ml-drift --name main --query properties.outputs.workspace.value --output tsv)
az ml online-endpoint delete --yes --name $(az deployment group show --resource-group rg-clone-ml-drift --name main --query properties.outputs.endpoint.value --output tsv) --resource-group rg-clone-ml-drift --workspace-name $(az deployment group show --resource-group rg-clone-ml-drift --name main --query properties.outputs.workspace.value --output tsv)
az ml schedule trigger --name iris-drift-monitor --resource-group rg-clone-ml-drift --workspace-name $(az deployment group show --resource-group rg-clone-ml-drift --name main --query properties.outputs.workspace.value --output tsv)
az ml job stream --name $(az ml job list --max-results 1 --query "[0].name" --output tsv --resource-group rg-clone-ml-drift --workspace-name $(az deployment group show --resource-group rg-clone-ml-drift --name main --query properties.outputs.workspace.value --output tsv)) --resource-group rg-clone-ml-drift --workspace-name $(az deployment group show --resource-group rg-clone-ml-drift --name main --query properties.outputs.workspace.value --output tsv)
```

The first two commands create the monitor and delete the endpoint: the flowers are already saved, and the check needs its cores. The other two start a check and follow it to the end, for about one hour. With fewer than 20 free cores the check waits in a queue, without an error.

## 5. Read the drift

```bash
dotnet run --project dotnet/ReadDrift -- $(az deployment group show --resource-group rg-clone-ml-drift --name main --query properties.outputs.container.value --output tsv)
```

```text
600 flowers compared with the 105 of the training
petal_length   0.660  drift
petal_width    0.484  drift
sepal_length   0.112
sepal_width    0.108
```

Each number is a distance. 0 means that the values are spread as in the training, and above 0.15 the column has drifted.

## 6. Delete everything

```bash
az group delete --name rg-clone-ml-drift --yes
```

Azure keeps a deleted workspace for 14 days. To create this example again before then, use another group name, as `start.cs` does at every run.

## How it works

- [deployment.yml](deployment.yml) turns on the data collection. The endpoint adds each request to a file in the storage, and the workspace sees that folder as the data asset `iris-requests`.
- [monitor.yml](monitor.yml) compares each column of the last seven days of requests with [iris.csv](iris-reference/iris.csv), the 105 flowers of the training. The distance is the normalized Wasserstein distance.
- The usual threshold is 0.1, here it is 0.15. The flowers that the program makes up are not the real ones, so their sepals are at 0.11 without any drift. Choose the threshold on your own data.
- The check runs on Spark machines that exist only while it works. The monitor starts a check every Monday, until you delete it with the group.
