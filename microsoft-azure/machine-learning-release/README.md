# Release a model only after a test

Trains a small neural network on Azure Machine Learning and releases it on an endpoint without touching the version in use. The new version must be accurate enough, then it must recognize three flowers of known species. After that it gets the traffic and the old version goes away. One console application does all the steps.

- **Time:** 1 hour and 20 minutes, mostly waiting
- **Cost:** about 65 cents
- **Guide:** [Automatic release of a model with Azure DevOps and Azure Machine Learning](https://www.extranetsrl.it/en/blog/azure-ml-rilascio-automatico/)

You need an Azure subscription where you can assign roles (an Owner can), the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) and the [.NET 10 SDK](https://dotnet.microsoft.com/download) or later. The example uses 10 cores of your Azure Machine Learning quota, for `Standard_E2s_v3` machines. Sign in with `az login`.

## Run it

```bash
git clone https://github.com/Laurianti/clone-and-run.git
cd clone-and-run
dotnet run start.cs machine-learning-release
```

The last command waits for Enter, then creates the resources and runs the program. When you press Enter again, it deletes everything. It uses the commands below: you can also copy them one at a time from this folder, in Bash or in PowerShell 7.

## 1. Create the resources

```bash
az provider register --namespace Microsoft.Cdn --wait
az provider register --namespace Microsoft.PolicyInsights --wait
az provider register --namespace Microsoft.ApiManagement --wait
az group create --name rg-clone-ml-release --location swedencentral
az deployment group create --resource-group rg-clone-ml-release --template-file main.bicep
```

The first three commands register three providers in your subscription: the endpoints of Azure Machine Learning need them.

## 2. Release the first version

```bash
dotnet run --project dotnet -- $(az account show --query id --output tsv) rg-clone-ml-release $(az deployment group show --resource-group rg-clone-ml-release --name main --query properties.outputs.workspace.value --output tsv) hidden=8 epochs=200
```

The first release also creates the endpoint:

```text
   0.1 min  training iris-20261226-165749 --hidden 8 --epochs 200 --lr 0.01
  15.8 min  accuracy 1.0000
  15.8 min  registered iris-model version 1
  16.9 min  endpoint iris-mlw-... created
  16.9 min  deploying iris-1 with no traffic
  37.0 min  flower 0: expected 0, got 0 at 98% ok
  37.0 min  flower 1: expected 1, got 1 at 76% ok
  37.0 min  flower 2: expected 2, got 2 at 79% ok
  37.3 min  iris-1 has all the traffic
```

The first release is the slowest: the cluster downloads the environment and Azure builds the image that runs the model. The next ones find both ready if you start them within 30 minutes.

A new role can take a few minutes to work. If you get error 403, wait a minute and run the program again.

## 3. Try a network that is too small

With 2 neurons instead of 8 the accuracy stays below the minimum. The endpoint does not change:

```bash
dotnet run --project dotnet -- $(az account show --query id --output tsv) rg-clone-ml-release $(az deployment group show --resource-group rg-clone-ml-release --name main --query properties.outputs.workspace.value --output tsv) hidden=2 epochs=200
```

The program stops after the training:

```text
   0.1 min  training iris-20261226-173519 --hidden 2 --epochs 200 --lr 0.01
   2.1 min  accuracy 0.7333
   2.1 min  below 0.9: not released, the endpoint stays as it is
```

## 4. Release the second version

A longer training:

```bash
dotnet run --project dotnet -- $(az account show --query id --output tsv) rg-clone-ml-release $(az deployment group show --resource-group rg-clone-ml-release --name main --query properties.outputs.workspace.value --output tsv) hidden=8 epochs=300
```

The two versions run side by side until the new one passes the test:

```text
   0.1 min  training iris-20261226-173735 --hidden 8 --epochs 300 --lr 0.01
   3.6 min  accuracy 0.9778
   3.6 min  registered iris-model version 2
   3.6 min  deploying iris-2 with no traffic
  13.4 min  flower 0: expected 0, got 0 at 99% ok
  13.4 min  flower 1: expected 1, got 1 at 88% ok
  13.4 min  flower 2: expected 2, got 2 at 88% ok
  13.7 min  iris-2 has all the traffic
  19.1 min  iris-1 deleted
```

## 5. Delete everything

```bash
az group delete --name rg-clone-ml-release --yes
```

Azure keeps a deleted workspace for 14 days. To create this example again before then, use another group name, as `start.cs` does at every run.

## How it works

- [Program.cs](dotnet/Program.cs) uploads [train.py](train.py), trains the model on the cluster and reads its accuracy. Below 0.9 it stops there.
- The new version starts next to the one in use, with no traffic. The header `azureml-model-deployment` sends the three test flowers to it. Then one change to the endpoint moves all the traffic, so its callers never wait.
- Each version has its own machine. The program deletes the old version, and the machine of the last one stays on until you delete the resources.
- The guide starts the same steps from Azure DevOps, at every change of the training.
