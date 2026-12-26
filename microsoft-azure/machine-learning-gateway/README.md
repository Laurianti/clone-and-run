# Put a gateway in front of a model

Deploys a small model that recognizes iris flowers on Azure Machine Learning and puts API Management in front of it. The gateway signs in to the model with a managed identity, refuses the requests that miss a measure of the flower and limits the calls. A console application sends correct and broken requests.

- **Time:** 45 minutes, mostly waiting
- **Cost:** about 20 cents
- **Guide:** [A gateway in front of a model on Azure Machine Learning with API Management and .NET](https://www.extranetsrl.it/en/blog/azure-ml-gateway/)

You need an Azure subscription where you can assign roles (an Owner can), the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) and the [.NET 10 SDK](https://dotnet.microsoft.com/download) or later. On Windows the Azure CLI must be [the 64-bit one](https://learn.microsoft.com/cli/azure/install-azure-cli-windows#migrate-to-64-bit-azure-cli): the 32-bit one cannot install the `ml` extension. The example uses up to 8 cores of your Azure Machine Learning quota for a `Standard_E2s_v3` machine, and 4 more while Azure builds the image of the model. Sign in with `az login`.

## Run it

```bash
git clone https://github.com/Laurianti/clone-and-run.git
cd clone-and-run
dotnet run start.cs machine-learning-gateway
```

The last command waits for Enter, then creates the resources and runs the program. When you press Enter again, it deletes everything. It uses the commands below: you can also copy them one at a time from this folder, in Bash or in PowerShell 7.

## 1. Create the resources

```bash
az extension add --name ml --upgrade --yes
az provider register --namespace Microsoft.Cdn --wait
az provider register --namespace Microsoft.PolicyInsights --wait
az group create --name rg-clone-ml-gateway --location westeurope
az deployment group create --resource-group rg-clone-ml-gateway --template-file main.bicep
```

The second and third commands register two providers in your subscription: the endpoints of Azure Machine Learning need them.

## 2. Deploy the model

```bash
az ml online-deployment create --file deployment.yml --all-traffic --endpoint-name $(az deployment group show --resource-group rg-clone-ml-gateway --name main --query properties.outputs.endpoint.value --output tsv) --resource-group rg-clone-ml-gateway --workspace-name $(az deployment group show --resource-group rg-clone-ml-gateway --name main --query properties.outputs.workspace.value --output tsv)
```

It takes about 20 minutes.

## 3. Run the program

```bash
dotnet run --project dotnet -- $(az deployment group show --resource-group rg-clone-ml-gateway --name main --query properties.outputs.gatewayUri.value --output tsv) $(az rest --method post --url $(az deployment group show --resource-group rg-clone-ml-gateway --name main --query properties.outputs.keyUri.value --output tsv) --query primaryKey --output tsv)
```

```text
Correct client
  200: 10 responses, last: [[0.007825360198858164, 0.7933778929808926, 0.19879674682024912]]
  429: 5 responses, last: { "statusCode": 429, "message": "Rate limit is exceeded. Try again in 56 seconds." }
Waiting until the gateway accepts 10 calls again
Broken client
  400: 10 responses, last: { "statusCode": 400, "message": "Body of the request does not conform to the definition ... Array item count 3 is less than minimum count of 4. ..." }
  429: 5 responses, last: { "statusCode": 429, "message": "Rate limit is exceeded. Try again in 57 seconds." }
```

The three numbers are the probabilities of the three species: the flower is a versicolor, the second one. The gateway lets 10 calls a minute through. It answers the broken client itself and says what is wrong.

## 4. Delete everything

```bash
az group delete --name rg-clone-ml-gateway --yes
```

Azure keeps a deleted workspace for 14 days and a deleted API Management for 48 hours. To create this example again before then, use another group name, as `start.cs` does at every run.

## How it works

- [main.bicep](main.bicep) gives the managed identity of API Management a role on the endpoint only. The endpoint has no keys: who has no role on it must go through the gateway.
- [policy.xml](policy.xml) is the list of rules: 10 calls a minute for each key, a body that matches [iris-request.json](iris-request.json), then the token of the managed identity. A request that fails the first two never reaches the model.
- The clients have a key of the gateway. Each client can have its own, and you can revoke it without touching the model.
- The model in `iris-model` is ready to use: [train.py](train.py) made it.
