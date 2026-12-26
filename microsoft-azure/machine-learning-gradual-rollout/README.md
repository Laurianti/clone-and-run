# Release a new version of a model gradually

Puts two versions of a small model on the same Azure Machine Learning endpoint and moves the traffic to the new one step by step: first a copy of the requests, then 10% of them, then all. In between it goes back to the old version. A console application sends 100 requests and counts which version answers.

- **Time:** 1 hour and 10 minutes, mostly waiting
- **Cost:** about 45 cents
- **Guide:** [Gradual rollout of a model on Azure Machine Learning](https://www.extranetsrl.it/en/blog/azure-ml-rilascio-graduale/)

You need an Azure subscription where you can assign roles (an Owner can), the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) and the [.NET 10 SDK](https://dotnet.microsoft.com/download) or later. On Windows the Azure CLI must be [the 64-bit one](https://learn.microsoft.com/cli/azure/install-azure-cli-windows#migrate-to-64-bit-azure-cli): the 32-bit one cannot install the `ml` extension. The example uses up to 12 cores of your Azure Machine Learning quota for two `Standard_E2s_v3` machines, and 4 more while Azure builds the image of the models. Sign in with `az login`.

## Run it

```bash
git clone https://github.com/Laurianti/clone-and-run.git
cd clone-and-run
dotnet run start.cs machine-learning-gradual-rollout
```

The last command waits for Enter, then creates the resources and runs the program. When you press Enter again, it deletes everything. It uses the commands below: you can also copy them one at a time from this folder, in Bash or in PowerShell 7.

## 1. Create the resources

```bash
az extension add --name ml --upgrade --yes
az provider register --namespace Microsoft.Cdn --wait
az provider register --namespace Microsoft.PolicyInsights --wait
az provider register --namespace Microsoft.ApiManagement --wait
az group create --name rg-clone-gradual-rollout --location westeurope
az deployment group create --resource-group rg-clone-gradual-rollout --template-file main.bicep
```

The second, third and fourth commands register three providers in your subscription: the endpoints of Azure Machine Learning need them.

## 2. Deploy the two versions

```bash
az ml online-deployment create --file blue.yml --all-traffic --endpoint-name $(az deployment group show --resource-group rg-clone-gradual-rollout --name main --query properties.outputs.endpoint.value --output tsv) --resource-group rg-clone-gradual-rollout --workspace-name $(az deployment group show --resource-group rg-clone-gradual-rollout --name main --query properties.outputs.workspace.value --output tsv)
az ml online-deployment create --file green.yml --endpoint-name $(az deployment group show --resource-group rg-clone-gradual-rollout --name main --query properties.outputs.endpoint.value --output tsv) --resource-group rg-clone-gradual-rollout --workspace-name $(az deployment group show --resource-group rg-clone-gradual-rollout --name main --query properties.outputs.workspace.value --output tsv)
```

It takes about 35 minutes. `blue` has version 1 of the model and gets all the traffic, `green` has version 2 and gets none.

## 3. Compare them

```bash
dotnet run --project dotnet -- $(az deployment group show --resource-group rg-clone-gradual-rollout --name main --query properties.outputs.scoringUri.value --output tsv)
dotnet run --project dotnet -- $(az deployment group show --resource-group rg-clone-gradual-rollout --name main --query properties.outputs.scoringUri.value --output tsv) green
```

```text
blue: 100 responses, last [[0.14723890183789343, 0.3140935552145588, 0.5386675429475477]]
green: 100 responses, last [[0.007825360198858164, 0.7933778929808926, 0.19879674682024912]]
```

The first command calls the endpoint, and `blue` answers. The second one asks for `green`, which gets no traffic yet. The three numbers are the probabilities of the three species, and the flower is a versicolor, the second one: `blue` is wrong and `green` is right.

## 4. Copy part of the traffic to the new version

```bash
az ml online-endpoint update --name $(az deployment group show --resource-group rg-clone-gradual-rollout --name main --query properties.outputs.endpoint.value --output tsv) --mirror-traffic "green=20" --resource-group rg-clone-gradual-rollout --workspace-name $(az deployment group show --resource-group rg-clone-gradual-rollout --name main --query properties.outputs.workspace.value --output tsv)
dotnet run --project dotnet -- $(az deployment group show --resource-group rg-clone-gradual-rollout --name main --query properties.outputs.scoringUri.value --output tsv)
az ml online-deployment get-logs --name green --endpoint-name $(az deployment group show --resource-group rg-clone-gradual-rollout --name main --query properties.outputs.endpoint.value --output tsv) --lines 40 --resource-group rg-clone-gradual-rollout --workspace-name $(az deployment group show --resource-group rg-clone-gradual-rollout --name main --query properties.outputs.workspace.value --output tsv)
```

```text
blue: 100 responses, last [[0.14723890183789343, 0.3140935552145588, 0.5386675429475477]]
...
2026-12-26 17:39:16,011 I [64] azmlinfsrv - POST /score 200 8.688ms 65
...
2026-12-26 17:39:16,678 I [64] azmlinfsrv - POST /score 200 7.569ms 65
...
```

All the answers come from `blue`. Each copy leaves a `POST /score 200` line in the log of `green`: the new version receives real requests and answers them without errors. The command shows the last 40 lines. The `Error collecting` ones are about the data collection, which this example does not use.

## 5. Give it 10% of the traffic

```bash
az ml online-endpoint update --name $(az deployment group show --resource-group rg-clone-gradual-rollout --name main --query properties.outputs.endpoint.value --output tsv) --mirror-traffic "green=0" --traffic "blue=90 green=10" --resource-group rg-clone-gradual-rollout --workspace-name $(az deployment group show --resource-group rg-clone-gradual-rollout --name main --query properties.outputs.workspace.value --output tsv)
dotnet run --project dotnet -- $(az deployment group show --resource-group rg-clone-gradual-rollout --name main --query properties.outputs.scoringUri.value --output tsv)
```

```text
blue: 89 responses, last [[0.14723890183789343, 0.3140935552145588, 0.5386675429475477]]
green: 11 responses, last [[0.007825360198858164, 0.7933778929808926, 0.19879674682024912]]
```

The endpoint chooses at random for each request, so your numbers can be a little different.

## 6. Go back to the old version

```bash
az ml online-endpoint update --name $(az deployment group show --resource-group rg-clone-gradual-rollout --name main --query properties.outputs.endpoint.value --output tsv) --traffic "blue=100 green=0" --resource-group rg-clone-gradual-rollout --workspace-name $(az deployment group show --resource-group rg-clone-gradual-rollout --name main --query properties.outputs.workspace.value --output tsv)
dotnet run --project dotnet -- $(az deployment group show --resource-group rg-clone-gradual-rollout --name main --query properties.outputs.scoringUri.value --output tsv)
```

```text
blue: 100 responses, last [[0.14723890183789343, 0.3140935552145588, 0.5386675429475477]]
```

## 7. Move all the traffic to the new version

```bash
az ml online-endpoint update --name $(az deployment group show --resource-group rg-clone-gradual-rollout --name main --query properties.outputs.endpoint.value --output tsv) --traffic "blue=0 green=100" --resource-group rg-clone-gradual-rollout --workspace-name $(az deployment group show --resource-group rg-clone-gradual-rollout --name main --query properties.outputs.workspace.value --output tsv)
dotnet run --project dotnet -- $(az deployment group show --resource-group rg-clone-gradual-rollout --name main --query properties.outputs.scoringUri.value --output tsv)
az ml online-deployment delete --name blue --endpoint-name $(az deployment group show --resource-group rg-clone-gradual-rollout --name main --query properties.outputs.endpoint.value --output tsv) --yes --resource-group rg-clone-gradual-rollout --workspace-name $(az deployment group show --resource-group rg-clone-gradual-rollout --name main --query properties.outputs.workspace.value --output tsv)
```

```text
green: 100 responses, last [[0.007825360198858164, 0.7933778929808926, 0.19879674682024912]]
```

The last command deletes `blue` and its machine.

## 8. Delete everything

```bash
az group delete --name rg-clone-gradual-rollout --yes
```

Azure keeps a deleted workspace for 14 days. To create this example again before then, use another group name, as `start.cs` does at every run.

## How it works

- Both versions stay on, each on its own machine. A change of the traffic only changes how the endpoint shares out the requests, so going back takes one command and no new deployment.
- The mirrored requests go to `green` as well, but their answers are thrown away. The callers do not notice, and you see in the logs if the new version works with real traffic.
- The endpoint writes the name of the deployment in the `azureml-model-deployment` header of every answer. [Program.cs](dotnet/Program.cs) counts them. With the same header in the request it calls one version, whatever its share of the traffic.
- [train.py](train.py) made the two models. The training of version 1 stops after one iteration, so it is right one time in three.
