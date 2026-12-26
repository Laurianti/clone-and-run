# Fine-tune a model and call it

Trains `qwen3-32b` on Microsoft Foundry with 50 customer requests, deploys the trained model and asks it to classify new requests. The model learns to answer with the same JSON as the examples: a category and a priority.

- **Time:** 1 to 3 hours, mostly waiting
- **Cost:** about 10 cents
- **Guide:** [Fine-tune a model on Microsoft Foundry and call it from .NET](https://www.extranetsrl.it/en/blog/foundry-fine-tuning-dotnet/)

You need an Azure subscription where you can assign roles (an Owner can), the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) and the [.NET 10 SDK](https://dotnet.microsoft.com/download) or later. Sign in with `az login`.

## Run it

```bash
git clone https://github.com/Laurianti/clone-and-run.git
cd clone-and-run
dotnet run start.cs fine-tune-a-model
```

The last command waits for Enter, then creates the resources and runs the program. When you press Enter again, it deletes everything. It uses the commands below: you can also copy them one at a time from this folder, in Bash or in PowerShell 7.

## 1. Create the resources

```bash
az group create --name rg-clone-fine-tune --location swedencentral
az deployment group create --resource-group rg-clone-fine-tune --template-file main.bicep
```

## 2. Train the model

```bash
dotnet run --project dotnet/Train -- $(az deployment group show --resource-group rg-clone-fine-tune --name main --query properties.outputs.project.value --output tsv) training.jsonl validation.jsonl
```

The program uploads the two files, starts the training and shows what happens:

```text
19:57:06  Job enqueued. Waiting for jobs ahead to complete.
20:01:26  Job started.
20:02:28  Finetuning started.
20:02:30  Step 1: training loss=2.9888
20:02:39  Step 10: training loss=0.4671
20:02:49  Step 20: training loss=0.0153
20:02:59  Step 30: training loss=0.0024
20:03:04  Step 35: training loss=0.002
21:09:57  Job succeeded.
21:10:20  Training tokens billed: 15580
```

The training itself takes minutes, but the job waits in a queue on Azure. Nothing new may appear for one or two hours after `Finetuning started`. Then the steps arrive all together. If you stop the program, the training goes on. Run the same command again to follow it.

A new role can take a few minutes to work. If you get error 401 or 403, wait a minute and run the program again.

## 3. Deploy the trained model

```bash
az deployment group create --resource-group rg-clone-fine-tune --template-file trained-model.bicep --parameters trainedModel=$(az rest --resource https://ai.azure.com --url $(az deployment group show --resource-group rg-clone-fine-tune --name main --query properties.outputs.trainings.value --output tsv) --query "data[0].fine_tuned_model" --output tsv)
```

From now on the model costs about 30 cents an hour, until you delete it.

## 4. Classify new requests

```bash
dotnet run --project dotnet/Classify -- $(az deployment group show --resource-group rg-clone-fine-tune --name main --query properties.outputs.endpoint.value --output tsv)
```

A new model can take ten minutes to give its first answer. The program waits for it. The answers can change at every run:

```text
The card payment fails and the subscription expires today.
  -> {"category": "payment", "priority": "high"}

Do you have a phone number for support?
  -> {"category": "account", "priority": "low"}

The parcel arrived wet and the box is broken, but the contents look fine.
  -> {"category": "shipping", "priority": "medium"}
```

The first answer here is wrong: `payment` is not one of the five categories in the training file, where a request like this is `billing`. Check the category in your code before you use it.

## 5. Delete everything

```bash
az cognitiveservices account deployment delete --resource-group rg-clone-fine-tune --name $(az cognitiveservices account list --resource-group rg-clone-fine-tune --query "[0].name" --output tsv) --deployment-name classify-requests
az group delete --name rg-clone-fine-tune --yes
```

The first command is needed because Azure does not delete a Foundry resource with a trained model deployed in it.

Azure keeps a deleted Foundry resource for 48 hours. To create this example again before then, use another group name, as `start.cs` does at every run.

## How it works

- Each line of [training.jsonl](training.jsonl) is a short conversation: the instructions, a request and the right answer. The instructions do not list the five categories. The model learns them from the answers, but it can still invent one, as in step 4.
- [Classify/Program.cs](dotnet/Classify/Program.cs) sends the same instructions as the training file. Without them the trained model answers with advice, not with the JSON.
- [Train/Program.cs](dotnet/Train/Program.cs) goes through the examples 5 times, in batches of 8: 35 steps. The defaults make only 4 steps, and the training loss stops at 2.6.
- The guide trains `gpt-4.1-nano`. Azure no longer gives it to new customers, so this example trains `qwen3-32b`.
