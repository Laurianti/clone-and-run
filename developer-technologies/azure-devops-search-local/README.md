# Search a software project by meaning, on your computer

Searches the code, the wiki and the work items of a software project by meaning, with two small models that run on your computer. The sample project is an invented plant shop. Your own Azure DevOps project works too.

- **Time:** 1 minute, plus a download of 470 MB
- **Cost:** nothing
- **Guide:** [Search an Azure DevOps project from .NET, all local: multilingual embeddings, reranking and HNSW](https://www.extranetsrl.it/en/blog/azure-devops-ricerca-tutto-in-locale/)

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download) or later. On Windows you also need the [Visual C++ Redistributable](https://learn.microsoft.com/cpp/windows/latest-supported-vc-redist). A Mac must have an Apple processor, M1 or later.

## Run it

```bash
git clone https://github.com/Laurianti/clone-and-run.git
cd clone-and-run
dotnet run start.cs azure-devops-search-local
```

The last command builds the index, searches it and, when you press Enter, deletes everything. It uses the commands below: you can also copy them one at a time from this folder, in Bash or in PowerShell 7.

## 1. Build the index

```bash
dotnet run --project dotnet -- index
```

The first build downloads the packages from NuGet and the two models from Hugging Face. Then the program reads the folder [data](data): the files of two repositories, a wiki and seven work items.

```text
21 pieces read: 5 code, 2 doc, 1 test, 6 wiki, 7 workitem
index/: 21 new, 0 updated, 0 unchanged, 0 removed
```

## 2. Search

Ask with your own words. "On its way" is written nowhere in the project:

```bash
dotnet run --project dotnet -- search "Can I cancel an order that is already on its way?"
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

The answer to the next question is in two pages of the wiki:

```bash
dotnet run --project dotnet -- search "When can we release to production and who approves it?"
```

```text
 100%  wiki: Release process
       data/wiki/Release-process.md
       We release to production on Tuesday and Thursday, between 9:00 and 11:00. ...
  33%  wiki: Roles and approvals
       data/wiki/Roles-and-approvals.md
       | Role | Approves | | --- | --- | | Product owner | every release to production, and the order of the work items | ...
```

You can ask in another language. In French, "Who approves the release to production?" finds the same two pages:

```bash
dotnet run --project dotnet -- search "Qui approuve la mise en production ?"
```

When the answer is not in the project, all five passages are at 0%:

```bash
dotnet run --project dotnet -- search "How many days of holiday do we get?"
```

## Search your own Azure DevOps project

With the names of an organization and of a project, the same command reads the repositories, the wiki and the work items of that project. For this you also need the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli). Sign in with `az login`, with an account that can read the project: the organization must be connected to the Microsoft Entra directory of that account.

```bash
dotnet run --project dotnet -- index "YOUR-ORGANIZATION" "YOUR-PROJECT"
```

The new index replaces the one of the sample project. Then search as in step 2. The program changes nothing in Azure DevOps, and the text stays on your computer. A project with 142 files, pages and work items took less than a minute.

## 3. Delete everything

```bash
rm -r index
rm -r .cache
rm -r dotnet/bin
rm -r dotnet/obj
```

The models were in `dotnet/bin`. The packages stay in the NuGet cache, the `.nuget/packages` folder in your home folder: they take about 660 MB, most of it in `microsoft.ml.onnxruntime`.

## How it works

- [Embedder.cs](dotnet/Embedder.cs) turns every piece of text into 384 numbers that are close when the meaning is close. The model behind it, `multilingual-e5-small`, knows about 100 languages, so question and text can be in different ones.
- [HnswStore.cs](dotnet/HnswStore.cs) looks for candidates by meaning and also by words, which are better for names and codes. Then [Reranker.cs](dotnet/Reranker.cs) reads the question together with each of the best candidates and gives the percentage.
- The index is one text file for each source, in the folder `index`. When you run `index` again, the program computes only what changed. The guide keeps these files in Git and updates them every night with a pipeline.
- The licenses of the two models are MIT and Apache 2.0, but part of their training data is [MS MARCO](https://microsoft.github.io/msmarco/), released for non-commercial research. Before you use them in a product, look at the alternatives in the guide.
