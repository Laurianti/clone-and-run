# Classify images with AutoML

Trains an image classifier with AutoML, which tries models and parameters by itself and keeps the best one. The images are 500 pieces of clothing in 10 classes, from [Fashion-MNIST](https://github.com/zalandoresearch/fashion-mnist) ([MIT license](LICENSE-fashion-mnist.txt)). The best model goes to an endpoint, and a console application asks it about ten more images.

- **Time:** 1 hour and 20 minutes, mostly waiting
- **Cost:** about 70 cents
- **Guide:** [Image classification with AutoML on Azure Machine Learning and .NET](https://www.extranetsrl.it/en/blog/azure-ml-automl-immagini/)

You need an Azure subscription where you can assign roles (an Owner can), the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) and the [.NET 10 SDK](https://dotnet.microsoft.com/download) or later. On Windows the Azure CLI must be [the 64-bit one](https://learn.microsoft.com/cli/azure/install-azure-cli-windows#migrate-to-64-bit-azure-cli): the 32-bit one cannot install the `ml` extension. Sign in with `az login`.

The training needs a machine with a GPU. Its quota usually starts at 0 cores and only Microsoft can raise it. Ask for it once, before you start:

1. Open [Azure Machine Learning studio](https://ml.azure.com) without choosing a workspace, then **Quota**, your subscription and **Italy North**.
2. Tick **Standard NCASv3_T4 Family Cluster Dedicated vCPUs** and press **Request quota**.
3. In **New cores limit** type `4`, that is one `Standard_NC4as_T4_v3` machine, and press **Submit**.

In the test the request for Italy North was approved in one minute. West Europe refused it, because many ask for these machines there. The quota costs nothing: you pay for the machine only while it works.

## Run it

```bash
git clone https://github.com/Laurianti/clone-and-run.git
cd clone-and-run
dotnet run start.cs machine-learning-automl-images
```

The last command waits for Enter, then creates the resources and runs the program. When you press Enter again, it deletes everything. It uses the commands below: you can also copy them one at a time from this folder, in Bash or in PowerShell 7.

## 1. Create the resources

```bash
az extension add --name ml --upgrade --yes
az provider register --namespace Microsoft.Cdn --wait
az provider register --namespace Microsoft.PolicyInsights --wait
az provider register --namespace Microsoft.ApiManagement --wait
az group create --name rg-clone-automl-images --location italynorth
az deployment group create --resource-group rg-clone-automl-images --template-file main.bicep
```

The second, third and fourth commands register three providers in your subscription: the endpoints of Azure Machine Learning need them.

## 2. Train the model

```bash
dotnet run --project dotnet/TrainImageClassifier -- $(az account show --query id --output tsv) rg-clone-automl-images $(az deployment group show --resource-group rg-clone-automl-images --name main --query properties.outputs.workspace.value --output tsv) images
```

The training takes about 45 minutes. The address opens it in the studio, where you see the trials:

```text
400 images uploaded for training
100 images uploaded for validation
Submitted fashion-20261226175358
https://ml.azure.com/runs/fashion-20261226175358?wsid=...
  0.0 min  NotStarted
  0.5 min  Running
 44.9 min  Completed
Best model registered as fashion-classifier, accuracy 0.84
```

The accuracy changes a little at every training: from 0.83 to 0.87 in three tests.

A new role can take a few minutes to work. If you get error 403, wait a minute and run the program again.

## 3. Deploy the best model

```bash
az ml online-deployment create --file deployment.yml --all-traffic --endpoint-name $(az deployment group show --resource-group rg-clone-automl-images --name main --query properties.outputs.endpoint.value --output tsv) --resource-group rg-clone-automl-images --workspace-name $(az deployment group show --resource-group rg-clone-automl-images --name main --query properties.outputs.workspace.value --output tsv)
```

The deployment takes 15 to 20 minutes: Azure starts a machine and downloads the image that runs the model.

## 4. Classify new images

```bash
dotnet run --project dotnet/ClassifyImages -- $(az deployment group show --resource-group rg-clone-automl-images --name main --query properties.outputs.scoringUri.value --output tsv) samples
```

The name of each file is the right answer. The program prints the answer of the model and how sure it is:

```text
bag.png        bag        96%
boot.png       boot       93%
coat.png       coat       78%
dress.png      dress      92%
pullover.png   shirt      36%
sandal.png     sandal     98%
shirt.png      tshirt     45%
sneaker.png    sneaker    94%
trouser.png    trouser    100%
tshirt.png     tshirt     92%
```

Here two answers are wrong, the pullover and the shirt: they are the ones the model is least sure of. The numbers change at every training.

## 5. Delete everything

```bash
az group delete --name rg-clone-automl-images --yes
```

Azure keeps a deleted workspace for 14 days. To create this example again before then, use another group name, as `start.cs` does at every run.

## How it works

- [TrainImageClassifier](dotnet/TrainImageClassifier/Program.cs) uploads the images and writes two tables with the address and the class of each one. AutoML trains on four images out of five and measures the models on the others.
- The job names no model and no parameters: AutoML chooses them, once for each of the two trials. This mode is in preview.
- The cluster in [main.bicep](main.bicep) has no machine, and no cost, until the training starts.
- [deployment.yml](deployment.yml) asks for a machine with a 50 GB disk. The model does not fit on the 16 GB of a `Standard_D2as_v4`.
