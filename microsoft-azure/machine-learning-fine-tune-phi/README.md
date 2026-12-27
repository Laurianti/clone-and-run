# Fine-tune Phi-4-mini and run it on your computer

Trains Phi-4-mini, a small language model by Microsoft, to turn a customer request into JSON with a category and a priority. A second job makes the model small enough for a PC. Then a console application runs it on your computer, without Azure.

- **Time:** 1 hour, mostly waiting
- **Cost:** about 50 cents
- **Guide:** [Fine-tune Phi-4-mini on Azure Machine Learning and use it from .NET on your computer](https://www.extranetsrl.it/en/blog/azure-ml-fine-tuning-phi/)

You need an Azure subscription where you can assign roles (an Owner can), the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) and the [.NET 10 SDK](https://dotnet.microsoft.com/download) or later. On Windows you also need the [Visual C++ Redistributable](https://learn.microsoft.com/cpp/windows/latest-supported-vc-redist). On Windows the Azure CLI must be [the 64-bit one](https://learn.microsoft.com/cli/azure/install-azure-cli-windows#migrate-to-64-bit-azure-cli): the 32-bit one cannot install the `ml` extension. A Mac must have an Apple processor, M1 or later. The example downloads the converted model to your computer, 2.5 GB, and the program needs 4 GB of free memory. Sign in with `az login`.

The training needs a machine with a GPU. Its quota usually starts at 0 cores and only Microsoft can raise it. Ask for it once, before you start:

1. Open [Azure Machine Learning studio](https://ml.azure.com) without choosing a workspace, then **Quota**, your subscription and **Italy North**.
2. Tick **Standard NCASv3_T4 Family Cluster Dedicated vCPUs** and press **Request quota**.
3. In **New cores limit** type `4`, that is one `Standard_NC4as_T4_v3` machine, and press **Submit**.

In the test the request for Italy North was approved in one minute. West Europe refused it, because many ask for these machines there. The quota costs nothing: you pay for the machine only while it works.

## Run it

```bash
git clone https://github.com/Laurianti/clone-and-run.git
cd clone-and-run
dotnet run start.cs machine-learning-fine-tune-phi
```

The last command waits for Enter, then creates the resources and runs the program. When you press Enter again, it deletes everything. It uses the commands below: you can also copy them one at a time from this folder, in Bash or in PowerShell 7.

## 1. Create the resources

```bash
az extension add --name ml --upgrade --yes
az group create --name rg-clone-fine-tune-phi --location italynorth
az deployment group create --resource-group rg-clone-fine-tune-phi --template-file main.bicep
```

## 2. Train the model

```bash
az ml job create --file train.yml --stream --resource-group rg-clone-fine-tune-phi --workspace-name $(az deployment group show --resource-group rg-clone-fine-tune-phi --name main --query properties.outputs.workspace.value --output tsv)
```

The training takes about 25 minutes, almost all of them to start the machine and download its image. The program asks the model the ten requests of [validation.jsonl](data/validation.jsonl) before and after the training. These are the most useful lines of the output:

```text
[base] NO  The amount on the September invoice is different from the quote.  ->  '{\n  "request_type": "invoice_discrepancy",...
base_accuracy = 0.000
trained in 58 s, 7.6 GB of GPU memory
[tuned] OK  The amount on the September invoice is different from the quote.  ->  '{"category": "billing", "priority": "medium"}'
tuned_accuracy = 0.600
```

## 3. Convert the model

```bash
az ml job create --file convert.yml --stream --resource-group rg-clone-fine-tune-phi --workspace-name $(az deployment group show --resource-group rg-clone-fine-tune-phi --name main --query properties.outputs.workspace.value --output tsv)
```

The conversion takes about 15 minutes.

## 4. Download the model

```bash
az ml model download --name phi-4-mini-classifier --version 1 --download-path . --resource-group rg-clone-fine-tune-phi --workspace-name $(az deployment group show --resource-group rg-clone-fine-tune-phi --name main --query properties.outputs.workspace.value --output tsv)
```

The download takes about ten minutes and shows no progress. You do not need AzCopy, the tool that the command recommends.

## 5. Run the model on your computer

```bash
dotnet run --project dotnet -- phi-4-mini-classifier/model data/validation.jsonl
```

The program asks the same ten requests, and every answer comes from your computer:

```text
Model loaded in 7.3 s
OK  1.0 s  The amount on the September invoice is different from the quote.
           {"category": "billing", "priority": "medium"}
OK  0.9 s  Do you accept PayPal?
           {"category": "billing", "priority": "low"}
OK  1.0 s  The production server is not responding, customers cannot place orders.
           {"category": "technical", "priority": "high"}
...
7 right answers out of 10
```

The converted model is less precise, so a few answers differ from those of step 2.

## 6. Delete everything

```bash
az group delete --name rg-clone-fine-tune-phi --yes
rm -r phi-4-mini-classifier
```

The second command deletes the model from your computer: skip it if you want to keep it. Azure keeps a deleted workspace for 14 days. To create this example again before then, use another group name, as `start.cs` does at every run.

## How it works

- [train.py](train/train.py) trains a LoRA adapter on 50 requests with the right answer. The adapter is 0.6% of the parameters and the rest of the model does not change, so 8 GB of GPU memory are enough.
- [convert.py](convert/convert.py) merges the adapter into the model and converts it to 4-bit ONNX for the CPU. The model goes from 7.7 GB to 2.5 GB.
- The two clusters in [main.bicep](main.bicep) have no machines, and no cost, until a job starts.
- [Program.cs](dotnet/Program.cs) loads the model with [ONNX Runtime GenAI](https://github.com/microsoft/onnxruntime-genai) and never calls Azure. It writes each request in the format that Phi expects.
