# Read a Key Vault secret with a managed identity

Reads a secret from Azure Key Vault without any password in the code or in the configuration. The same program runs first on your computer, with your account, and then on Azure Container Apps, with a managed identity.

- **Time:** 35 minutes, mostly waiting
- **Cost:** less than 1 cent
- **Guide:** [Read a Key Vault secret from .NET, with no password in the code](https://www.extranetsrl.it/en/blog/key-vault-identita-gestita-dotnet/)

You need an Azure subscription where you can assign roles (an Owner can), the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) and the [.NET 10 SDK](https://dotnet.microsoft.com/download) or later. Sign in with `az login`.

Azure builds the image, with `az acr build`. Microsoft has [paused this command](https://learn.microsoft.com/azure/container-registry/container-registry-tasks-overview) on subscriptions with free credits.

## Run it

```bash
git clone https://github.com/Laurianti/clone-and-run.git
cd clone-and-run
dotnet run start.cs key-vault-managed-identity
```

The last command waits for Enter, then creates the resources and runs the program. When you press Enter again, it deletes everything. It uses the commands below: you can also copy them one at a time from this folder, in Bash or in PowerShell 7.

## 1. Create the resources

```bash
az group create --name rg-clone-key-vault-managed-identity --location westeurope
az deployment group create --resource-group rg-clone-key-vault-managed-identity --template-file main.bicep
```

## 2. Read the secret from your computer

```bash
dotnet run --project dotnet -- $(az deployment group show --resource-group rg-clone-key-vault-managed-identity --name main --query properties.outputs.vaultAddress.value --output tsv)
```

```text
Secret read: 36 characters.
```

A new role can take a few minutes to work. If you get error 403, wait a minute and run the program again.

## 3. Run the same program on Container Apps

```bash
az acr build --registry $(az deployment group show --resource-group rg-clone-key-vault-managed-identity --name main --query properties.outputs.registry.value --output tsv) --image vault-demo:1.0 dotnet
az deployment group create --resource-group rg-clone-key-vault-managed-identity --template-file app.bicep
curl --silent --show-error --write-out "\n" $(az deployment group show --resource-group rg-clone-key-vault-managed-identity --name app --query properties.outputs.address.value --output tsv)
```

```text
Refused: HTTP 403, Forbidden
```

The application has a managed identity, but that identity has no role on the Key Vault yet.

## 4. Give the application the role

```bash
az deployment group create --resource-group rg-clone-key-vault-managed-identity --template-file app.bicep --parameters canReadSecrets=true
curl --silent --show-error --fail --retry 20 --retry-delay 15 --retry-all-errors --write-out "\n" $(az deployment group show --resource-group rg-clone-key-vault-managed-identity --name app --query properties.outputs.address.value --output tsv)
```

A new role can take a few minutes to work, so the second command tries again every 15 seconds:

```text
curl: (22) The requested URL returned error: 403
curl: (22) The requested URL returned error: 403
Secret read: 36 characters.
```

## 5. Delete everything

```bash
az group delete --name rg-clone-key-vault-managed-identity --yes
```

It takes 25 to 30 minutes.

Azure keeps a deleted Key Vault for 7 days. To create this example again before then, use another group name, as `start.cs` does at every run.

## How it works

- `DefaultAzureCredential` in [Program.cs](dotnet/Program.cs) looks for an identity in the place where it runs. On your computer it finds your `az login` session, on Container Apps the managed identity. The code is the same.
- The secret is a value that [main.bicep](main.bicep) generates. It is a secure parameter, so it does not stay in the history of the deployment, and the program prints only its length.
- [app.bicep](app.bicep) creates the application. With `canReadSecrets=true` it also gives the application the role Key Vault Secrets User, which reads secrets and nothing else.
