# Search for the best hyperparameters

Trains the same small neural network on Azure Machine Learning with many combinations of neurons, epochs and learning rate, and keeps the most accurate model. The first search tries 20 combinations at random. A console application starts a second one around the best values.

- **Time:** 55 minutes, mostly waiting
- **Cost:** about 45 cents
- **Guide:** [Hyperparameter search for a neural network on Azure Machine Learning and .NET](https://www.extranetsrl.it/en/blog/azure-ml-ricerca-iperparametri/)

You need an Azure subscription where you can assign roles (an Owner can), the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) and the [.NET 10 SDK](https://dotnet.microsoft.com/download) or later. On Windows the Azure CLI must be [the 64-bit one](https://learn.microsoft.com/cli/azure/install-azure-cli-windows#migrate-to-64-bit-azure-cli): the 32-bit one cannot install the `ml` extension. The example uses 6 cores of your Azure Machine Learning quota, for three `Standard_D2s_v3` machines. Sign in with `az login`.

## Run it

```bash
git clone https://github.com/Laurianti/clone-and-run.git
cd clone-and-run
dotnet run start.cs machine-learning-hyperparameters
```

The last command waits for Enter, then creates the resources and runs the program. When you press Enter again, it deletes everything. It uses the commands below: you can also copy them one at a time from this folder, in Bash or in PowerShell 7.

## 1. Create the resources

```bash
az extension add --name ml --upgrade --yes
az group create --name rg-clone-hyperparameters --location swedencentral
az deployment group create --resource-group rg-clone-hyperparameters --template-file main.bicep
```

## 2. Start the first search

```bash
az ml job create --file search.yml --resource-group rg-clone-hyperparameters --workspace-name $(az deployment group show --resource-group rg-clone-hyperparameters --name main --query properties.outputs.workspace.value --output tsv)
```

The search goes on by itself on Azure.

## 3. Run the program

```bash
dotnet run --project dotnet -- $(az account show --query id --output tsv) rg-clone-hyperparameters $(az deployment group show --resource-group rg-clone-hyperparameters --name main --query properties.outputs.workspace.value --output tsv)
```

The program waits for the first search, starts the second one, waits again and registers the best model. The values change at every run:

```text
iris-search
   0.1 min  Running
  26.8 min  Completed
Accuracy of 19 trials: 1.0000 1.0000 1.0000 0.9778 0.9778 0.9778 0.9778 0.9778 0.9778 0.7333 0.6667 0.6667 0.6667 0.6667 0.3556 0.3333 0.3333 0.3333 0.0889
Best trial: iris-search_6, {"epochs": 200, "hidden": 16, "lr": 0.01}
iris-narrow-20261226-174643
   0.0 min  Running
  12.1 min  Completed
Accuracy of 20 trials: 1.0000 1.0000 1.0000 1.0000 1.0000 1.0000 1.0000 1.0000 1.0000 1.0000 1.0000 1.0000 1.0000 1.0000 0.9778 0.9778 0.9778 0.9778 0.9778 0.6222
Best trial: iris-narrow-20261226-174643_11, {"hidden": 16, "epochs": 30, "lr": 0.038133748075192105}
Registered iris-model version 1
```

The first search stops the worst trials early: they are missing from its list.

## 4. Delete everything

```bash
az group delete --name rg-clone-hyperparameters --yes
```

Azure keeps a deleted workspace for 14 days. To create this example again before then, use another group name, as `start.cs` does at every run.

## How it works

- [search.yml](search.yml) describes the first search: the values to try, the metric to maximize and the rule that stops the worst trials early. Azure Machine Learning runs [train.py](train/train.py) once for each combination.
- [conda.yml](conda.yml) is the environment of the training. A search does not accept the PyTorch environments that Azure Machine Learning has ready, so Azure builds this one before the first trial.
- [Program.cs](dotnet/Program.cs) takes everything from the first search except the values, which are closer to the best ones. Its Bayesian sampling chooses each combination from the results of the previous ones.
- The cluster in [main.bicep](main.bicep) has no machines until a search starts, then up to three: one for each trial at the same time.
