# An HTTP function that asks for a key

Publishes a C# function on Azure Functions, on the Flex Consumption plan, and calls it. The function answers only to whoever has its key.

- **Time:** 5 minutes
- **Cost:** less than 1 cent
- **Guide:** [An HTTP function on Azure Functions in .NET, from the portal](https://www.extranetsrl.it/en/blog/azure-functions-dotnet/)

You need an Azure subscription where you can assign roles (an Owner can), the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) and the [.NET 10 SDK](https://dotnet.microsoft.com/download) or later. Sign in with `az login`.

## Run it

```bash
git clone https://github.com/Laurianti/clone-and-run.git
cd clone-and-run
dotnet run start.cs functions-http
```

The last command waits for Enter, then creates the resources and runs the program. When you press Enter again, it deletes everything. It uses the commands below: you can also copy them one at a time from this folder, in Bash or in PowerShell 7.

## 1. Create the resources

```bash
az group create --name rg-clone-functions-http --location westeurope
az deployment group create --resource-group rg-clone-functions-http --template-file main.bicep
```

## 2. Publish the function

```bash
dotnet publish dotnet --configuration Release
az functionapp deployment source config-zip --resource-group rg-clone-functions-http --name $(az deployment group show --resource-group rg-clone-functions-http --name main --query properties.outputs.app.value --output tsv) --src dotnet/bin/functions-http.zip
```

A new role can take a few minutes to work. If the second command fails with `BlobUploadFailedException`, wait a minute and run it again.

## 3. Call it with the key

The command reads the key from Azure and sends it in the `x-functions-key` header:

```bash
curl --silent --show-error --fail --header "x-functions-key: $(az functionapp function keys list --resource-group rg-clone-functions-http --name $(az deployment group show --resource-group rg-clone-functions-http --name main --query properties.outputs.app.value --output tsv) --function-name Hello --query default --output tsv)" "$(az deployment group show --resource-group rg-clone-functions-http --name main --query properties.outputs.address.value --output tsv)/api/Hello?name=Ada"
```

```text
Hello, Ada!
```

## 4. Call it without the key

```bash
curl --silent --show-error --include "$(az deployment group show --resource-group rg-clone-functions-http --name main --query properties.outputs.address.value --output tsv)/api/Hello?name=Ada"
```

```text
HTTP/1.1 401 Unauthorized
```

In the first minute after publishing, a call can get error 404. Wait a minute and run the command again.

## 5. Delete everything

```bash
az group delete --name rg-clone-functions-http --yes
```

## How it works

- `AuthorizationLevel.Function` in [Hello.cs](dotnet/Hello.cs) is what asks for the key. Azure creates the key. Whoever has it can call the function, so keep it out of your code.
- `dotnet publish` also writes `bin/functions-http.zip`, the package for Azure. A target in [FunctionsHttp.csproj](dotnet/FunctionsHttp.csproj) does it, so the command is the same on every system.
- [main.bicep](main.bicep) turns off the storage account keys and the publishing passwords. The function app reads its package with its own identity, and you publish it with your sign-in.
- To run the function on your computer, install the [Azure Functions Core Tools](https://learn.microsoft.com/azure/azure-functions/functions-run-local) and run `func start --dotnet-isolated` in the `dotnet` folder. There the key is not checked.
