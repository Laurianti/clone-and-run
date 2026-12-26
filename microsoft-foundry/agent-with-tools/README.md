# Let an agent call a C# function

Deploys `gpt-5-mini` on Microsoft Foundry and runs an agent written with Microsoft Agent Framework. The agent answers questions about a shop: to read the stock, it calls a C# function of the program.

- **Time:** 5 to 10 minutes, mostly waiting
- **Cost:** less than 1 cent
- **Guide:** [A .NET agent that calls a C# function, with Microsoft Agent Framework](https://www.extranetsrl.it/en/blog/agent-framework-strumenti-dotnet/)

You need an Azure subscription where you can assign roles (an Owner can), the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) and the [.NET 10 SDK](https://dotnet.microsoft.com/download) or later. Sign in with `az login`.

## Run it

```bash
git clone https://github.com/Laurianti/clone-and-run.git
cd clone-and-run
dotnet run start.cs agent-with-tools
```

The last command waits for Enter, then creates the resources and runs the program. When you press Enter again, it deletes everything. It uses the commands below: you can also copy them one at a time from this folder, in Bash or in PowerShell 7.

## 1. Create the resources

```bash
az group create --name rg-clone-agent-with-tools --location swedencentral
az deployment group create --resource-group rg-clone-agent-with-tools --template-file main.bicep
```

## 2. Run the program

```bash
dotnet run --project dotnet -- $(az deployment group show --resource-group rg-clone-agent-with-tools --name main --query properties.outputs.endpoint.value --output tsv)
```

The line with `[tool]` comes from the function: it shows when the agent calls it, and with which item. The words of the answer change at every run:

```text
Question: How many monitors are left, and how much do two of them cost?

  [tool] GetStock("Monitor")

Answer: There are 3 monitors left. One costs 199.00 euro, so two cost 398.00 euro (2 × 199.00 = 398.00).
```

A new role or a new deployment can take a few minutes to work. If you get error 401, 403 or 404, wait a minute and run the program again.

## 3. Ask your own questions

With two items in the question, the agent calls the function twice:

```bash
dotnet run --project dotnet -- $(az deployment group show --resource-group rg-clone-agent-with-tools --name main --query properties.outputs.endpoint.value --output tsv) "I need one keyboard and two network cables. Are they in stock, and what is the total?"
```

With an item the shop does not sell, the agent asks the function and does not make up an answer:

```bash
dotnet run --project dotnet -- $(az deployment group show --resource-group rg-clone-agent-with-tools --name main --query properties.outputs.endpoint.value --output tsv) "Do you have a mouse?"
```

## 4. Delete everything

```bash
az group delete --name rg-clone-agent-with-tools --yes
```

Azure keeps a deleted Foundry resource for 48 hours. To create this example again before then, use another group name, as `start.cs` does at every run.

## How it works

- `AIFunctionFactory.Create(Shop.GetStock)` in [Program.cs](dotnet/Program.cs) describes the function to the model: its name, its parameter and the `[Description]` texts. The model never sees the code.
- When the model wants the function, the agent runs it on your computer and sends back the line it returns. The rest of the stock never leaves the program.
- The instructions of the agent say to never guess quantities or prices.
- [main.bicep](main.bicep) creates the Foundry resource, a project, the model deployment and the role that lets you call the model. The keys are turned off: you sign in with Microsoft Entra ID.
