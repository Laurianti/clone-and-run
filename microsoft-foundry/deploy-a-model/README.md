# Deploy a model and call it

Deploys `gpt-5-mini` on Microsoft Foundry and asks it a question from a console application. You sign in with Microsoft Entra ID, so there are no keys.

- **Time:** 5 to 15 minutes, mostly waiting
- **Cost:** less than 1 cent
- **Guide:** [Deploy a model on Microsoft Foundry and call it from .NET](https://www.extranetsrl.it/en/blog/microsoft-foundry-deploy-model-dotnet/)

You need an Azure subscription where you can assign roles (an Owner can), the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) and the [.NET 10 SDK](https://dotnet.microsoft.com/download) or later. Sign in with `az login`.

## Run it

```bash
git clone https://github.com/Laurianti/clone-and-run.git
cd clone-and-run
dotnet run start.cs deploy-a-model
```

The last command waits for Enter, then creates the resources and runs the program. When you press Enter again, it deletes everything. It uses the commands below: you can also copy them one at a time from this folder, in Bash or in PowerShell 7.

## 1. Create the resources

```bash
az group create --name rg-clone-deploy-a-model --location swedencentral
az deployment group create --resource-group rg-clone-deploy-a-model --template-file main.bicep
```

## 2. Run the program

```bash
dotnet run --project dotnet -- $(az deployment group show --resource-group rg-clone-deploy-a-model --name main --query properties.outputs.endpoint.value --output tsv)
```

The answer changes at every run:

```text
An Azure resource group is a logical container for related Azure resources that you deploy, manage and delete together.
```

A new role or a new deployment can take a few minutes to work. If you get error 401, 403 or 404, wait a minute and run the program again.

## 3. Delete everything

```bash
az group delete --name rg-clone-deploy-a-model --yes
```

Azure keeps a deleted Foundry resource for 48 hours. To create this example again before then, use another group name, as `start.cs` does at every run.

## How it works

- [main.bicep](main.bicep) creates the Foundry resource, a project, the model deployment and the role that lets you call the model. The role goes to whoever runs the deployment.
- `disableLocalAuth: true` turns the keys off. The only way in is a Microsoft Entra ID sign-in.
- [Program.cs](dotnet/Program.cs) gets the sign-in from the Azure CLI through `DefaultAzureCredential`.
