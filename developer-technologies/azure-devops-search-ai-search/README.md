# Search a software project with local models and Azure AI Search

Searches the code, the wiki and the work items of a software project by meaning, with the models on your computer and the index on Azure AI Search. The sample project is an invented plant shop. Your own Azure DevOps project works too.

- **Time:** 5 to 20 minutes, plus a download of 450 MB
- **Cost:** nothing
- **Guide:** [Search an Azure DevOps project from .NET, store on Azure: local models and Azure AI Search](https://www.extranetsrl.it/en/blog/azure-devops-ricerca-archivio-su-azure/)

You need an Azure subscription where you can assign roles (an Owner can), the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) and the [.NET 10 SDK](https://dotnet.microsoft.com/download) or later. On Windows you also need the [Visual C++ Redistributable](https://learn.microsoft.com/cpp/windows/latest-supported-vc-redist). A Mac must have an Apple processor, M1 or later. Sign in with `az login`.

A subscription can have one free search service. If yours already has it, add `--parameters searchSku=basic` to the second command of step 1, in this file, before you start. That service costs about 10 cents an hour.

## Run it

```bash
git clone https://github.com/Laurianti/clone-and-run.git
cd clone-and-run
dotnet run start.cs azure-devops-search-ai-search
```

The last command waits for Enter, then creates the resources and runs the program. When you press Enter again, it deletes everything. It uses the commands below: you can also copy them one at a time from this folder, in Bash or in PowerShell 7.

## 1. Create the resources

```bash
az group create --name rg-clone-devops-ai-search --location swedencentral
az deployment group create --resource-group rg-clone-devops-ai-search --template-file main.bicep
```

Azure creates the search service in a minute or in fifteen, depending on the moment.

## 2. Build the index

```bash
dotnet run --project dotnet -- index $(az deployment group show --resource-group rg-clone-devops-ai-search --name main --query properties.outputs.search.value --output tsv)
```

The first build downloads the packages from NuGet and the two models from Hugging Face. Then the program reads the folder [data](data): the files of two repositories, a wiki and seven work items. It computes the vectors on your computer and sends them to the service with the text.

```text
21 pieces read: 5 code, 2 doc, 1 test, 6 wiki, 7 workitem
index 'pieces' on Azure AI Search: 21 documents
```

A new role can take a few minutes to work. If you get error 401 or 403, wait a minute and run the program again.

## 3. Search

Ask with your own words. "On its way" is written nowhere in the project:

```bash
dotnet run --project dotnet -- search $(az deployment group show --resource-group rg-clone-devops-ai-search --name main --query properties.outputs.search.value --output tsv) "Can I cancel an order that is already on its way?"
```

The program prints five passages, the best first. The percentage says how well a passage answers the question:

```text
  81%  workitem: User Story #102: Cancel an order before it ships
       data/work-items.json
       State: Closed Tags: orders Description: As a customer I want to cancel an order while it is still in the warehouse, ...
  12%  code: orders-api/src/Order.cs
       data/repositories/orders-api/src/Order.cs
       namespace Orders; public enum OrderStatus { Draft, Confirmed, Shipped, Delivered, Cancelled } ...
```

The answer to the next question is in two pages of the wiki, "Release process" and "Roles and approvals":

```bash
dotnet run --project dotnet -- search $(az deployment group show --resource-group rg-clone-devops-ai-search --name main --query properties.outputs.search.value --output tsv) "When can we release to production and who approves it?"
```

You can ask in another language. In French, "Who approves the release to production?" finds the same two pages:

```bash
dotnet run --project dotnet -- search $(az deployment group show --resource-group rg-clone-devops-ai-search --name main --query properties.outputs.search.value --output tsv) "Qui approuve la mise en production ?"
```

When the answer is not in the project, all five passages are at 0%:

```bash
dotnet run --project dotnet -- search $(az deployment group show --resource-group rg-clone-devops-ai-search --name main --query properties.outputs.search.value --output tsv) "How many days of holiday do we get?"
```

## Search your own Azure DevOps project

With the resources of step 1 and the names of an organization and of a project, the program reads the repositories, the wiki and the work items of that project. The organization must be connected to the Microsoft Entra directory you signed in to.

```bash
dotnet run --project dotnet -- index $(az deployment group show --resource-group rg-clone-devops-ai-search --name main --query properties.outputs.search.value --output tsv) "YOUR-ORGANIZATION" "YOUR-PROJECT"
```

The new index replaces the one of the sample project. Then search as in step 3. The program changes nothing in Azure DevOps. A project with 230 pieces of text took one minute.

## 4. Delete everything

```bash
az group delete --name rg-clone-devops-ai-search --yes
rm -r dotnet/bin
rm -r dotnet/obj
```

The models were in `dotnet/bin`. The packages stay in the NuGet cache, the `.nuget/packages` folder in your home folder: they take about 590 MB, most of it in `microsoft.ml.onnxruntime`.

## How it works

- [Embedder.cs](dotnet/Embedder.cs) turns every piece of text into 384 numbers that are close when the meaning is close. The model behind it, `multilingual-e5-small`, knows about 100 languages, so question and text can be in different ones.
- [MevdStore.cs](dotnet/MevdStore.cs) asks Azure AI Search for the candidates: the service looks for them by words and by numbers, then merges the two lists. Then [Reranker.cs](dotnet/Reranker.cs), on your computer, reads the question together with each of the best candidates and gives the percentage.
- The program talks to the service through [Microsoft.Extensions.VectorData](https://learn.microsoft.com/dotnet/ai/vector-stores/overview), and the index comes from the attributes in [PieceRecord.cs](dotnet/PieceRecord.cs). Another store with hybrid search can take the place of Azure AI Search: it takes its package and one changed line in [Program.cs](dotnet/Program.cs).
- The licenses of the two models are MIT and Apache 2.0, but part of their training data is [MS MARCO](https://microsoft.github.io/msmarco/), released for non-commercial research. Before you use them in a product, look at the alternatives in [the guide of the local version](https://www.extranetsrl.it/en/blog/azure-devops-ricerca-tutto-in-locale/).
