# Train a model with a pipeline

Splits the training of a small neural network into three steps that Azure Machine Learning runs in order: data preparation, training, evaluation. The last step registers the model only if it is accurate enough. A console application runs the same pipeline again with other parameters.

- **Time:** 40 minutes, mostly waiting
- **Cost:** about 25 cents
- **Guide:** [Training pipeline on Azure Machine Learning](https://www.extranetsrl.it/en/blog/azure-ml-pipeline-addestramento/)

You need an Azure subscription where you can assign roles (an Owner can), the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) and the [.NET 10 SDK](https://dotnet.microsoft.com/download) or later. On Windows the Azure CLI must be [the 64-bit one](https://learn.microsoft.com/cli/azure/install-azure-cli-windows#migrate-to-64-bit-azure-cli): the 32-bit one cannot install the `ml` extension. The example uses 2 cores of your Azure Machine Learning quota, for one `Standard_E2s_v3` machine. Sign in with `az login`.

## Run it

```bash
git clone https://github.com/Laurianti/clone-and-run.git
cd clone-and-run
dotnet run start.cs machine-learning-pipeline
```

The last command waits for Enter, then creates the resources and runs the program. When you press Enter again, it deletes everything. It uses the commands below: you can also copy them one at a time from this folder, in Bash or in PowerShell 7.

## 1. Create the resources

```bash
az extension add --name ml --upgrade --yes
az group create --name rg-clone-ml-pipeline --location swedencentral
az deployment group create --resource-group rg-clone-ml-pipeline --template-file main.bicep
```

## 2. Run the pipeline

```bash
az ml component create --file prepare/prepare.yml --resource-group rg-clone-ml-pipeline --workspace-name $(az deployment group show --resource-group rg-clone-ml-pipeline --name main --query properties.outputs.workspace.value --output tsv)
az ml component create --file train/train.yml --resource-group rg-clone-ml-pipeline --workspace-name $(az deployment group show --resource-group rg-clone-ml-pipeline --name main --query properties.outputs.workspace.value --output tsv)
az ml component create --file evaluate/evaluate.yml --resource-group rg-clone-ml-pipeline --workspace-name $(az deployment group show --resource-group rg-clone-ml-pipeline --name main --query properties.outputs.workspace.value --output tsv)
az ml job create --file pipeline.yml --stream --resource-group rg-clone-ml-pipeline --workspace-name $(az deployment group show --resource-group rg-clone-ml-pipeline --name main --query properties.outputs.workspace.value --output tsv)
az ml job show --name iris-hidden-8 --query tags --resource-group rg-clone-ml-pipeline --workspace-name $(az deployment group show --resource-group rg-clone-ml-pipeline --name main --query properties.outputs.workspace.value --output tsv)
```

The first three commands register the steps, the fourth runs the pipeline and waits for the end, about 20 minutes. The last one shows the outcome:

```text
{
  "accuracy": "1.0000",
  "registered": "iris-model:1"
}
```

## 3. Run it again from .NET

This time the network has 2 neurons and trains for less time:

```bash
dotnet run --project dotnet -- $(az account show --query id --output tsv) rg-clone-ml-pipeline $(az deployment group show --resource-group rg-clone-ml-pipeline --name main --query properties.outputs.workspace.value --output tsv) hidden=2 epochs=30 lr=0.001
```

This network is not accurate enough, so the pipeline does not register it:

```text
Submitted iris-20261226-160807: hidden=2 epochs=30 lr=0.001
   0.0 min  NotStarted
   0.5 min  Running
   2.0 min  Completed
accuracy 0.3333, registered: no
```

## 4. Run it every week

```bash
az ml schedule create --file schedule.yml --resource-group rg-clone-ml-pipeline --workspace-name $(az deployment group show --resource-group rg-clone-ml-pipeline --name main --query properties.outputs.workspace.value --output tsv)
```

The pipeline now starts every Monday at 6:00 UTC, until you delete the resources.

## 5. Delete everything

```bash
az group delete --name rg-clone-ml-pipeline --yes
```

Azure keeps a deleted workspace for 14 days. To create this example again before then, use another group name, as `start.cs` does at every run.

## How it works

- Each step is a component: a Python program and a YAML file with its inputs, its outputs and its environment. [pipeline.yml](pipeline.yml) connects them.
- [evaluate.py](evaluate/evaluate.py) measures the accuracy on 45 flowers that the training has not seen. Below 0.9 it does not register the model.
- [Program.cs](dotnet/Program.cs) builds the same pipeline from the registered components. The data step does not run again: its code and its inputs are the same, so Azure reuses its output.
- The steps run one after the other on the same machine. The cluster in [main.bicep](main.bicep) turns it on for a pipeline, and off after 10 minutes without work.
