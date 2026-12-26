# Search documents by meaning

Creates a vector index on Azure AI Search and looks for the texts closest to a question. A model on Microsoft Foundry turns texts and question into vectors, lists of numbers that are close when the meaning is close.

- **Time:** 5 to 15 minutes, mostly waiting
- **Cost:** less than 1 cent
- **Guide:** [Vector search with Azure AI Search from .NET](https://www.extranetsrl.it/en/blog/azure-ai-search-vettoriale-dotnet/)

You need an Azure subscription where you can assign roles (an Owner can), the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) and the [.NET 10 SDK](https://dotnet.microsoft.com/download) or later. Sign in with `az login`.

A subscription can have one free search service. If yours already has it, add `--parameters searchSku=basic` to the second command of step 1, in this file, before you start. That service costs about 10 cents an hour.

## Run it

```bash
git clone https://github.com/Laurianti/clone-and-run.git
cd clone-and-run
dotnet run start.cs vector-search
```

The last command waits for Enter, then creates the resources and runs the program. When you press Enter again, it deletes everything. It uses the commands below: you can also copy them one at a time from this folder, in Bash or in PowerShell 7.

## 1. Create the resources

```bash
az group create --name rg-clone-vector-search --location swedencentral
az deployment group create --resource-group rg-clone-vector-search --template-file main.bicep
```

## 2. Run the program

```bash
dotnet run --project dotnet -- $(az deployment group show --resource-group rg-clone-vector-search --name main --query properties.outputs.search.value --output tsv) $(az deployment group show --resource-group rg-clone-vector-search --name main --query properties.outputs.models.value --output tsv)
```

The number on the left says how close the text is to the question:

```text
Index 'documents' ready.
Uploaded 5 documents.

Question: how do I remove everything at once?

0.6087  A resource group gathers the resources of a solution and is deleted in one go.
0.5299  Azure Bastion opens the desktop of a virtual machine inside the browser.
0.5221  Azure Container Apps runs containers without managing machines or Kubernetes.
```

A new role or a new deployment can take a few minutes to work. If you get error 401, 403 or 404, wait a minute and run the program again.

## 3. Delete everything

```bash
az group delete --name rg-clone-vector-search --yes
```

Azure keeps a deleted Foundry resource for 48 hours. To create this example again before then, use another group name, as `start.cs` does at every run.

## How it works

- The right text comes first although it shares no word with the question: "remove" and "at once" are not in it. A search by words would not find it.
- The index in [Program.cs](dotnet/Program.cs) has a vector field with 1536 numbers, because `text-embedding-3-small` returns 1536 numbers for each text. With another model the two must change together.
- [main.bicep](main.bicep) gives you three roles: one to create the index, one to write and read the documents, one to call the model.
- The keys of both services are turned off. The program signs in with `DefaultAzureCredential`, which uses the sign-in of the Azure CLI.
