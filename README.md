# clone-and-run

37 examples for Azure, Microsoft Foundry and .NET. Each one starts with one command, which creates its resources, runs the program and deletes everything.

```bash
git clone https://github.com/Laurianti/clone-and-run.git
cd clone-and-run
az login
dotnet run start.cs deploy-a-model
```

The last command shows the time, the cost and the Azure subscription, and waits. Press Enter, and it runs the commands written in the README of the example. At the end it waits again: press Enter, and it deletes everything. Until then, the resources cost money.

Every run creates a new resource group, and its name starts with `rg-clone-`. This command lists the ones that are still there:

```bash
az group list --query "[?starts_with(name, 'rg-clone-')].name" --output tsv
```

If you prefer one command at a time, open the folder of the example and copy them. They work in Bash and in PowerShell 7. The programs look for the account of Visual Studio before the one of `az login`: if yours are different, first set the environment variable `AZURE_TOKEN_CREDENTIALS` to `AzureCliCredential`.

You need:

- an Azure subscription where you can assign roles (an Owner can)
- the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli)
- the [.NET 10 SDK](https://dotnet.microsoft.com/download) or later

Some examples need less, a few need something more: the README of each one says it.

## Examples

### [Data Platform](data-platform/)

| Example | Time | Cost |
| --- | --- | --- |
| [Cosmos DB without keys behind Azure Functions](data-platform/cosmos-db-keyless-functions/) | 25 minutes | less than 1 cent |
| [Load CSV files into Azure SQL with Data Factory](data-platform/data-factory-csv-to-sql/) | 10 minutes | about 7 cents |
| [Restore an Azure SQL database to one minute earlier](data-platform/azure-sql-point-in-time-restore/) | 20 minutes | about 8 cents |
| [Use Azure SQL without a password](data-platform/azure-sql-passwordless/) | 6 minutes | nothing |

### [Developer Technologies](developer-technologies/)

| Example | Time | Cost |
| --- | --- | --- |
| [Ask questions about a software project](developer-technologies/azure-devops-search-azure/) | 5 to 15 minutes | less than 1 cent |
| [Run a transformer in the browser](developer-technologies/transformer-blazor/) | 5 minutes | nothing |
| [Run two .NET services and a cache with Aspire](developer-technologies/aspire-hello-world/) | 5 minutes, plus a download of 350 MB | nothing |
| [Search a software project by meaning, on your computer](developer-technologies/azure-devops-search-local/) | 1 minute, plus a download of 470 MB | nothing |
| [Search a software project with local models and Azure AI Search](developer-technologies/azure-devops-search-ai-search/) | 5 to 20 minutes, plus a download of 450 MB | nothing |
| [Train a small transformer in C#](developer-technologies/transformer-torchsharp/) | 3 minutes | nothing |

### [Internet of Things](internet-of-things/)

| Example | Time | Cost |
| --- | --- | --- |
| [Read telemetry from an IoT hub](internet-of-things/iot-hub-telemetry/) | 8 minutes | nothing |

### [Microsoft Azure](microsoft-azure/)

| Example | Time | Cost |
| --- | --- | --- |
| [A firewall in front of an API](microsoft-azure/application-gateway-waf/) | 55 minutes | about 55 cents |
| [A scale set that grows and shrinks with the load](microsoft-azure/vm-scale-set-autoscale/) | 35 minutes | about 20 cents |
| [An HTTP function that asks for a key](microsoft-azure/functions-http/) | 5 minutes | less than 1 cent |
| [Classify images with AutoML](microsoft-azure/machine-learning-automl-images/) | 1 hour and 20 minutes | about 70 cents |
| [Encrypt a storage account with your own key](microsoft-azure/storage-customer-managed-key/) | 30 minutes | less than 1 cent |
| [Failover between two regions with Front Door](microsoft-azure/front-door-failover/) | 1 hour | about 15 cents |
| [Fine-tune Phi-4-mini and run it on your computer](microsoft-azure/machine-learning-fine-tune-phi/) | 1 hour | about 70 cents |
| [Get an alert when a model returns errors](microsoft-azure/machine-learning-alerts/) | 45 minutes | about 20 cents |
| [Notice when the data of a model drifts](microsoft-azure/machine-learning-drift/) | 1 hour and 30 minutes | about $3 |
| [Put a gateway in front of a model](microsoft-azure/machine-learning-gateway/) | 45 minutes | about 20 cents |
| [Reach a closed storage account through a private endpoint](microsoft-azure/storage-private-endpoint/) | 10 minutes | less than 1 cent |
| [Release a model only after a test](microsoft-azure/machine-learning-release/) | 1 hour and 20 minutes | about 65 cents |
| [Release a new version of a model gradually](microsoft-azure/machine-learning-gradual-rollout/) | 1 hour and 10 minutes | about 45 cents |
| [Retrain a model when new data arrives](microsoft-azure/machine-learning-retraining/) | 40 minutes | about 25 cents |
| [Search for the best hyperparameters](microsoft-azure/machine-learning-hyperparameters/) | 55 minutes | about 45 cents |
| [Trace every call to a model](microsoft-azure/machine-learning-tracing/) | 50 minutes | about 20 cents |
| [Train a model with a pipeline](microsoft-azure/machine-learning-pipeline/) | 40 minutes | about 25 cents |
| [Train a neural network and call it](microsoft-azure/machine-learning-first-network/) | 1 hour and 10 minutes | about 50 cents |
| [Two readers share an Event Hub](microsoft-azure/event-hubs-partitions/) | 15 minutes | about 4 cents |
| [Versions, soft delete and immutability on Azure Storage](microsoft-azure/storage-immutability/) | 5 minutes | less than 1 cent |

### [Microsoft Foundry](microsoft-foundry/)

| Example | Time | Cost |
| --- | --- | --- |
| [Deploy a model and call it](microsoft-foundry/deploy-a-model/) | 5 to 15 minutes | less than 1 cent |
| [Fine-tune a model and call it](microsoft-foundry/fine-tune-a-model/) | 1 to 3 hours | about 10 cents |
| [Hide personal data before the model reads a document](microsoft-foundry/redact-before-the-model/) | 5 to 15 minutes | less than 1 cent |
| [Let an agent call a C# function](microsoft-foundry/agent-with-tools/) | 5 to 10 minutes | less than 1 cent |
| [Search documents by meaning](microsoft-foundry/vector-search/) | 5 to 15 minutes | less than 1 cent |

### [Security](security/)

| Example | Time | Cost |
| --- | --- | --- |
| [Read a Key Vault secret with a managed identity](security/key-vault-managed-identity/) | 35 minutes | less than 1 cent |

## How the examples are made

- **Tested from the first command to the last.** Times and costs come from those runs.
- **No keys.** Programs sign in with Microsoft Entra ID. Where a service has no other way, the README says so.
- **Each folder stands alone.** You can copy it and delete the rest.
- **[Built again every week](https://github.com/Laurianti/clone-and-run/actions/workflows/build.yml),** to catch packages that break them.

## License

[MIT](LICENSE)
