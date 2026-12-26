# Retrain a model when new data arrives

Uploads a CSV file to storage and lets Azure do the rest: the new file starts a pipeline, the pipeline trains a small neural network and registers it only if it is more accurate than the model in use. A console application uploads three versions of the data and shows what happens to each one.

- **Time:** 40 minutes, mostly waiting
- **Cost:** about 25 cents
- **Guide:** [Retrain a model when new data arrives, with Azure Machine Learning, Event Grid and .NET](https://www.extranetsrl.it/en/blog/azure-ml-riaddestramento-automatico/)

You need an Azure subscription where you can assign roles (an Owner can), the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) and the [.NET 10 SDK](https://dotnet.microsoft.com/download) or later. On Windows the Azure CLI must be [the 64-bit one](https://learn.microsoft.com/cli/azure/install-azure-cli-windows#migrate-to-64-bit-azure-cli): the 32-bit one cannot install the `ml` extension. The example uses 2 cores of your Azure Machine Learning quota, for one `Standard_E2s_v3` machine. Sign in with `az login`.

## Run it

```bash
git clone https://github.com/Laurianti/clone-and-run.git
cd clone-and-run
dotnet run start.cs machine-learning-retraining
```

The last command waits for Enter, then creates the resources and runs the program. When you press Enter again, it deletes everything. It uses the commands below: you can also copy them one at a time from this folder, in Bash or in PowerShell 7.

## 1. Create the resources

```bash
az extension add --name ml --upgrade --yes
az provider register --namespace Microsoft.EventGrid --wait
az group create --name rg-clone-ml-retraining --location swedencentral
az deployment group create --resource-group rg-clone-ml-retraining --template-file main.bicep
```

The second command enables Event Grid in your subscription: it is the service that tells the Logic App about new files.

## 2. Deploy the pipeline

```bash
az ml data create --name iris-test --version 1 --type uri_file --path data/iris-test.csv --resource-group rg-clone-ml-retraining --workspace-name $(az deployment group show --resource-group rg-clone-ml-retraining --name main --query properties.outputs.workspace.value --output tsv)
az ml batch-deployment create --file deployment.yml --endpoint-name $(az deployment group show --resource-group rg-clone-ml-retraining --name main --query properties.outputs.endpoint.value --output tsv) --resource-group rg-clone-ml-retraining --workspace-name $(az deployment group show --resource-group rg-clone-ml-retraining --name main --query properties.outputs.workspace.value --output tsv)
```

The first command registers the 45 flowers that measure every model.

## 3. Upload the first data

Six flowers, two for each species:

```bash
dotnet run --project dotnet -- $(az account show --query id --output tsv) rg-clone-ml-retraining $(az deployment group show --resource-group rg-clone-ml-retraining --name main --query properties.outputs.workspace.value --output tsv) data/iris-v1.csv
```

There is no model in use yet, so the pipeline registers this one:

```text
Uploaded new-data/20261226-162423-iris-v1.csv
   0.2 min  pipelinejob-fe3a1375-...
   0.2 min  Running
  20.8 min  Completed
Accuracy: new model 0.8444, model in use none
Registered: iris-model:1
```

The first pipeline is the slowest: the cluster starts a machine and downloads the environment. The next ones find both ready if you start them within 10 minutes.

A new role can take a few minutes to work. If you get error 403, wait a minute and run the program again.

## 4. Upload better data

105 flowers:

```bash
dotnet run --project dotnet -- $(az account show --query id --output tsv) rg-clone-ml-retraining $(az deployment group show --resource-group rg-clone-ml-retraining --name main --query properties.outputs.workspace.value --output tsv) data/iris-v2.csv
```

The new model is better than the one in use, so the pipeline registers it:

```text
Uploaded new-data/20261226-164527-iris-v2.csv
   0.2 min  pipelinejob-8bfc8763-...
   0.2 min  Running
   2.7 min  Completed
Accuracy: new model 1.0000, model in use 0.8444
Registered: iris-model:2
```

## 5. Upload worse data

The same 105 flowers, 42 of them with the wrong species:

```bash
dotnet run --project dotnet -- $(az account show --query id --output tsv) rg-clone-ml-retraining $(az deployment group show --resource-group rg-clone-ml-retraining --name main --query properties.outputs.workspace.value --output tsv) data/iris-v3.csv
```

The new model is worse, so the one in use stays:

```text
Uploaded new-data/20261226-164822-iris-v3.csv
   0.2 min  pipelinejob-ab16457b-...
   0.2 min  Running
   2.7 min  Completed
Accuracy: new model 0.8444, model in use 1.0000
Registered: no
```

## 6. Delete everything

```bash
az group delete --name rg-clone-ml-retraining --yes
```

Azure keeps a deleted workspace for 14 days. To create this example again before then, use another group name, as `start.cs` does at every run.

## How it works

- [main.bicep](main.bicep) creates a Logic App that receives an event for each file in the `new-data` folder and calls the endpoint of the pipeline. It signs in with a managed identity.
- The managed identity and its roles exist before the Logic App: it subscribes to the events as soon as it is created, and without the roles it fails.
- [retrain.yml](retrain.yml) is the pipeline: [train.py](train/train.py) trains the network, [compare.py](compare/compare.py) measures it and the model in use on the same flowers, and registers it only if it is better.
- [Program.cs](dotnet/Program.cs) uploads the file and then only looks: it finds the pipeline that the Logic App has started and waits for its outcome.
