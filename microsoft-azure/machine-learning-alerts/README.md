# Get an alert when a model returns errors

Deploys a small model on Azure Machine Learning with an alert rule on its errors. A console application plays two clients, and one of them forgets a measure of the flower. After a few minutes the alert fires, and the program finds the cause in the logs of the model.

- **Time:** 45 minutes, mostly waiting
- **Cost:** about 20 cents
- **Guide:** [Alerts and incidents of a model on Azure Machine Learning](https://www.extranetsrl.it/en/blog/azure-ml-avvisi/)

You need an Azure subscription where you can assign roles (an Owner can), the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) and the [.NET 10 SDK](https://dotnet.microsoft.com/download) or later. On Windows the Azure CLI must be [the 64-bit one](https://learn.microsoft.com/cli/azure/install-azure-cli-windows#migrate-to-64-bit-azure-cli): the 32-bit one cannot install the `ml` extension. The example uses up to 8 cores of your Azure Machine Learning quota for a `Standard_E2s_v3` machine, and 4 more while Azure builds the image of the model. Sign in with `az login`.

## Run it

```bash
git clone https://github.com/Laurianti/clone-and-run.git
cd clone-and-run
dotnet run start.cs machine-learning-alerts
```

The last command waits for Enter, then creates the resources and runs the program. When you press Enter again, it deletes everything. It uses the commands below: you can also copy them one at a time from this folder, in Bash or in PowerShell 7.

## 1. Create the resources

```bash
az extension add --name ml --upgrade --yes
az provider register --namespace Microsoft.Cdn --wait
az provider register --namespace Microsoft.PolicyInsights --wait
az provider register --namespace Microsoft.ApiManagement --wait
az group create --name rg-clone-ml-alerts --location westeurope
az deployment group create --resource-group rg-clone-ml-alerts --template-file main.bicep
```

The second, third and fourth commands register three providers in your subscription: the endpoints of Azure Machine Learning need them.

## 2. Deploy the model

```bash
az ml online-deployment create --file deployment.yml --all-traffic --endpoint-name $(az deployment group show --resource-group rg-clone-ml-alerts --name main --query properties.outputs.endpoint.value --output tsv) --resource-group rg-clone-ml-alerts --workspace-name $(az deployment group show --resource-group rg-clone-ml-alerts --name main --query properties.outputs.workspace.value --output tsv)
```

It takes about 20 minutes.

## 3. Run the program

```bash
dotnet run --project dotnet -- $(az deployment group show --resource-group rg-clone-ml-alerts --name main --query properties.outputs.scoringUri.value --output tsv) $(az deployment group show --resource-group rg-clone-ml-alerts --name main --query properties.outputs.logWorkspaceId.value --output tsv) $(az account show --query id --output tsv) rg-clone-ml-alerts
```

```text
Two clients call the model, one request a second each, until the alert fires
The alert fired after 5 minutes
  correct client: 308 responses with code 200, last: [[0.007825360198858164, 0.7933778929808926, 0.19879674682024912]]
  broken client: 306 responses with code 424, last: {"message": "An unexpected error occurred in scoring script. Check the logs for more info."}
Looking for the cause in the logs of the endpoint
  306 times: mlflow.exceptions.MlflowException: Model is missing inputs ['petal_width'].
```

## 4. Delete everything

```bash
az group delete --name rg-clone-ml-alerts --yes
```

Azure keeps a deleted workspace for 14 days. To create this example again before then, use another group name, as `start.cs` does at every run.

The alert stays in the list of Azure Monitor for 30 days, then Azure deletes it.

## How it works

- [main.bicep](main.bicep) creates the rule next to the endpoint. Every minute it looks at the last five, and it fires above 10 errors a minute on average. It counts only the answers of the `4xx` class: without this dimension it would count the correct ones too.
- The caller gets code 424 and a message that does not say the cause. The cause is in what the model writes, and the endpoint sends it to Log Analytics.
- The rule sends no e-mail: for that you need an action group with your address, as in the guide. When the errors stop, the alert closes by itself after about 10 minutes.
- The model in `iris-model` is ready to use: [train.py](train.py) made it.
