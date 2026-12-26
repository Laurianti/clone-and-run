# Ask questions about a software project

Answers questions about the code, the wiki and the work items of a software project, and cites its sources. Azure AI Search finds the passages, then `gpt-5.4-mini` on Microsoft Foundry writes the answer. The sample project is an invented plant shop. Your own Azure DevOps project works too.

- **Time:** 5 to 15 minutes, mostly waiting
- **Cost:** less than 1 cent
- **Guide:** [Search an Azure DevOps project from .NET, all on Azure: Azure AI Search and Foundry](https://www.extranetsrl.it/en/blog/azure-devops-ricerca-tutto-su-azure/)

You need an Azure subscription where you can assign roles (an Owner can), the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) and the [.NET 10 SDK](https://dotnet.microsoft.com/download) or later. Sign in with `az login`.

A subscription can have one free search service. If yours already has it, add `--parameters searchSku=basic` to the second command of step 1, in this file, before you start. That service costs about 10 cents an hour.

## Run it

```bash
git clone https://github.com/Laurianti/clone-and-run.git
cd clone-and-run
dotnet run start.cs azure-devops-search-azure
```

The last command waits for Enter, then creates the resources and runs the program. When you press Enter again, it deletes everything. It uses the commands below: you can also copy them one at a time from this folder, in Bash or in PowerShell 7.

## 1. Create the resources

```bash
az group create --name rg-clone-devops-azure --location swedencentral
az deployment group create --resource-group rg-clone-devops-azure --template-file main.bicep
```

## 2. Build the index

```bash
dotnet run --project dotnet -- index $(az deployment group show --resource-group rg-clone-devops-azure --name main --query properties.outputs.search.value --output tsv) $(az deployment group show --resource-group rg-clone-devops-azure --name main --query properties.outputs.models.value --output tsv)
```

The program reads the folder [data](data): the files of two repositories, a wiki and seven work items. A model turns every piece of text into a vector, and texts and vectors go into the index:

```text
21 pieces read: 5 code, 2 doc, 1 test, 6 wiki, 7 workitem
index 'pieces' on Azure AI Search: 21 documents
```

A new role or a new deployment can take a few minutes to work. If you get error 401, 403 or 404, wait a minute and run the program again.

## 3. Ask

```bash
dotnet run --project dotnet -- ask $(az deployment group show --resource-group rg-clone-devops-azure --name main --query properties.outputs.search.value --output tsv) $(az deployment group show --resource-group rg-clone-devops-azure --name main --query properties.outputs.models.value --output tsv) "Where is the logic that stops a shipped order from being cancelled?"
```

The words of the answer change at every run. Under the answer you find the passages it cites:

```text
The logic is in orders-api/src/Order.cs, in the Order.Cancel() method. It throws a RuleException when the status is Shipped or Delivered, which prevents a shipped order from being cancelled [1].

[1] code: orders-api/src/Order.cs
    data/repositories/orders-api/src/Order.cs
```

The answer to the next question is in two pages of the wiki:

```bash
dotnet run --project dotnet -- ask $(az deployment group show --resource-group rg-clone-devops-azure --name main --query properties.outputs.search.value --output tsv) $(az deployment group show --resource-group rg-clone-devops-azure --name main --query properties.outputs.models.value --output tsv) "When can we release to production and who approves it?"
```

For this one the model has to look at the state of the work items:

```bash
dotnet run --project dotnet -- ask $(az deployment group show --resource-group rg-clone-devops-azure --name main --query properties.outputs.search.value --output tsv) $(az deployment group show --resource-group rg-clone-devops-azure --name main --query properties.outputs.models.value --output tsv) "Which bugs about shipping are still open?"
```

You can ask in another language, for example "Who approves the release to production?" in French:

```bash
dotnet run --project dotnet -- ask $(az deployment group show --resource-group rg-clone-devops-azure --name main --query properties.outputs.search.value --output tsv) $(az deployment group show --resource-group rg-clone-devops-azure --name main --query properties.outputs.models.value --output tsv) "Qui approuve la mise en production ?"
```

When the answer is not in the project, the model says so:

```bash
dotnet run --project dotnet -- ask $(az deployment group show --resource-group rg-clone-devops-azure --name main --query properties.outputs.search.value --output tsv) $(az deployment group show --resource-group rg-clone-devops-azure --name main --query properties.outputs.models.value --output tsv) "How many days of holiday do we get?"
```

```text
The passages do not say how many days of holiday you get.
```

## Ask about your own Azure DevOps project

With the resources of step 1 and the names of an organization and of a project, the program reads the repositories, the wiki and the work items of that project. The organization must be connected to the Microsoft Entra directory you signed in to.

```bash
dotnet run --project dotnet -- index $(az deployment group show --resource-group rg-clone-devops-azure --name main --query properties.outputs.search.value --output tsv) $(az deployment group show --resource-group rg-clone-devops-azure --name main --query properties.outputs.models.value --output tsv) "YOUR-ORGANIZATION" "YOUR-PROJECT"
```

The new index replaces the one of the sample project. Then ask as in step 3. The program changes nothing in Azure DevOps. A project with 230 pieces of text took a minute and a half.

## 4. Delete everything

```bash
az group delete --name rg-clone-devops-azure --yes
```

Azure keeps a deleted Foundry resource for 48 hours. To create this example again before then, use another group name, as `start.cs` does at every run.

## How it works

- [IndexBuilder.cs](dotnet/IndexBuilder.cs) uses `text-embedding-3-small`, which turns a text into 1,536 numbers. They are close when the meaning is close, so a question can find a text that uses other words.
- [Assistant.cs](dotnet/Assistant.cs) searches twice, by words and by vector: first in the source files only, then in everything. Without the first search, the pages that describe a rule hide the code that applies it. In the second search the semantic ranker of Azure AI Search puts the best passages first.
- The model receives seven passages at most and answers only from them. This is what lets it say that an answer is missing.
- The keys of both services are turned off. The program signs in with `DefaultAzureCredential`, which uses the sign-in of the Azure CLI, and [main.bicep](main.bicep) gives the roles to whoever runs it.
