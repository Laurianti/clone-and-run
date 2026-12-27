# Train a neural network and call it

Trains a small PyTorch network on Azure Machine Learning twice, with different settings, and deploys the better one. A console application sends it three iris flowers and gets the probability of each species.

- **Time:** 1 hour and 10 minutes, mostly waiting
- **Cost:** about 70 cents
- **Guide:** [Train a neural network on Azure Machine Learning and call it from .NET](https://www.extranetsrl.it/en/blog/azure-ml-rete-neurale-dotnet/)

You need an Azure subscription where you can assign roles (an Owner can), the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) and the [.NET 10 SDK](https://dotnet.microsoft.com/download) or later. On Windows the Azure CLI must be [the 64-bit one](https://learn.microsoft.com/cli/azure/install-azure-cli-windows#migrate-to-64-bit-azure-cli): the 32-bit one cannot install the `ml` extension. The example uses 4 cores of your Azure Machine Learning quota for two `Standard_D2s_v3` machines, then 8 for a `Standard_E2s_v3` one and 4 while Azure builds the image of the model. Sign in with `az login`.

## Run it

```bash
git clone https://github.com/Laurianti/clone-and-run.git
cd clone-and-run
dotnet run start.cs machine-learning-first-network
```

The last command waits for Enter, then creates the resources and runs the program. When you press Enter again, it deletes everything. It uses the commands below: you can also copy them one at a time from this folder, in Bash or in PowerShell 7.

## 1. Create the resources

```bash
az extension add --name ml --upgrade --yes
az provider register --namespace Microsoft.Cdn --wait
az provider register --namespace Microsoft.PolicyInsights --wait
az provider register --namespace Microsoft.ApiManagement --wait
az group create --name rg-clone-first-network --location westeurope
az deployment group create --resource-group rg-clone-first-network --template-file main.bicep
```

The second, third and fourth commands register three providers in your subscription: the endpoints of Azure Machine Learning need them.

## 2. Train two networks

The first one has 2 neurons and a short training, the second one has 8 neurons. They train at the same time:

```bash
az ml job create --file job.yml --name hidden-2 --set inputs.hidden=2 inputs.epochs=30 inputs.lr=0.001 --resource-group rg-clone-first-network --workspace-name $(az deployment group show --resource-group rg-clone-first-network --name main --query properties.outputs.workspace.value --output tsv)
az ml job create --file job.yml --name hidden-8 --resource-group rg-clone-first-network --workspace-name $(az deployment group show --resource-group rg-clone-first-network --name main --query properties.outputs.workspace.value --output tsv)
az ml job stream --name hidden-2 --resource-group rg-clone-first-network --workspace-name $(az deployment group show --resource-group rg-clone-first-network --name main --query properties.outputs.workspace.value --output tsv)
az ml job stream --name hidden-8 --resource-group rg-clone-first-network --workspace-name $(az deployment group show --resource-group rg-clone-first-network --name main --query properties.outputs.workspace.value --output tsv)
```

It takes about 20 minutes. Then look at the accuracy of each network:

```bash
az ml job show --name hidden-2 --query tags.accuracy --resource-group rg-clone-first-network --workspace-name $(az deployment group show --resource-group rg-clone-first-network --name main --query properties.outputs.workspace.value --output tsv)
az ml job show --name hidden-8 --query tags.accuracy --resource-group rg-clone-first-network --workspace-name $(az deployment group show --resource-group rg-clone-first-network --name main --query properties.outputs.workspace.value --output tsv)
```

```text
"0.3333"
"1.0000"
```

The first network recognizes one flower in three, like someone who guesses. The second one recognizes all the 45 flowers that the training has not seen.

## 3. Register the two models

```bash
az ml model create --name iris-model --version 1 --type mlflow_model --path azureml://jobs/hidden-2/outputs/artifacts/paths/model/ --resource-group rg-clone-first-network --workspace-name $(az deployment group show --resource-group rg-clone-first-network --name main --query properties.outputs.workspace.value --output tsv)
az ml model create --name iris-model --version 2 --type mlflow_model --path azureml://jobs/hidden-8/outputs/artifacts/paths/model/ --resource-group rg-clone-first-network --workspace-name $(az deployment group show --resource-group rg-clone-first-network --name main --query properties.outputs.workspace.value --output tsv)
```

## 4. Deploy the better one

```bash
az ml online-endpoint create --file endpoint.yml --name iris-$(az deployment group show --resource-group rg-clone-first-network --name main --query properties.outputs.workspace.value --output tsv) --resource-group rg-clone-first-network --workspace-name $(az deployment group show --resource-group rg-clone-first-network --name main --query properties.outputs.workspace.value --output tsv)
az ml online-deployment create --file deployment.yml --all-traffic --endpoint-name iris-$(az deployment group show --resource-group rg-clone-first-network --name main --query properties.outputs.workspace.value --output tsv) --resource-group rg-clone-first-network --workspace-name $(az deployment group show --resource-group rg-clone-first-network --name main --query properties.outputs.workspace.value --output tsv)
```

It takes about 30 minutes.

## 5. Run the program

```bash
dotnet run --project dotnet -- $(az ml online-endpoint show --name iris-$(az deployment group show --resource-group rg-clone-first-network --name main --query properties.outputs.workspace.value --output tsv) --resource-group rg-clone-first-network --workspace-name $(az deployment group show --resource-group rg-clone-first-network --name main --query properties.outputs.workspace.value --output tsv) --query scoring_uri --output tsv)
```

```text
HTTP 200
[{"0": 0.9828304052352905, "1": 0.017169447615742683, "2": 7.715385663686902e-08}, {"0": 0.006401199381798506, "1": 0.7643776535987854, "2": 0.2292211353778839}, {"0": 0.00015558366430923343, "1": 0.21182292699813843, "2": 0.788021445274353}]
```

`0` is setosa, `1` is versicolor and `2` is virginica. The first flower is a setosa at 98%, the second one a versicolor at 76%, the third one a virginica at 79%.

## 6. Delete everything

```bash
az group delete --name rg-clone-first-network --yes
```

Azure keeps a deleted workspace for 14 days. To create this example again before then, use another group name, as `start.cs` does at every run.

## How it works

- [train.py](training/train.py) logs its parameters and its metrics with MLflow, and saves the network as an MLflow model. This is why the deployment needs no scoring script: Azure writes it.
- [job.yml](job.yml) names a machine size and no cluster. Azure turns a machine on for each training and off at the end.
- Both trainings use the same file: `--set` changes the inputs from the command line.
- [endpoint.yml](endpoint.yml) turns the keys off. [Program.cs](dotnet/Program.cs) gets the sign-in from the Azure CLI through `DefaultAzureCredential`.
