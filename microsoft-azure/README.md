# Microsoft Azure

Functions, storage, networking, virtual machines and Azure Machine Learning.

| Example | What it does | Time | Cost |
| --- | --- | --- | --- |
| [A firewall in front of an API](application-gateway-waf/) | Puts the web application firewall of Application Gateway in front of a C# API. | 55 minutes | about 55 cents |
| [A scale set that grows and shrinks with the load](vm-scale-set-autoscale/) | Creates a scale set of Linux virtual machines behind a load balancer. | 35 minutes | about 20 cents |
| [An HTTP function that asks for a key](functions-http/) | Publishes a C# function on Azure Functions, on the Flex Consumption plan, and calls it. | 5 minutes | less than 1 cent |
| [Classify images with AutoML](machine-learning-automl-images/) | Trains an image classifier with AutoML, which tries models and parameters by itself and keeps the best one. | 1 hour and 20 minutes | about 70 cents |
| [Encrypt a storage account with your own key](storage-customer-managed-key/) | Creates a storage account encrypted with your own key, kept in Azure Key Vault. | 30 minutes | less than 1 cent |
| [Failover between two regions with Front Door](front-door-failover/) | Runs the same C# API in West Europe and in North Europe, behind Azure Front Door. | 1 hour | about 15 cents |
| [Fine-tune Phi-4-mini and run it on your computer](machine-learning-fine-tune-phi/) | Trains Phi-4-mini, a small language model by Microsoft, to turn a customer request into JSON with a category and a priority. | 1 hour | about 70 cents |
| [Get an alert when a model returns errors](machine-learning-alerts/) | Deploys a small model on Azure Machine Learning with an alert rule on its errors. | 45 minutes | about 20 cents |
| [Notice when the data of a model drifts](machine-learning-drift/) | Deploys a small model that recognizes iris flowers, saves the flowers that reach it and compares them with those of its training. | 1 hour and 30 minutes | about $3 |
| [Put a gateway in front of a model](machine-learning-gateway/) | Deploys a small model that recognizes iris flowers on Azure Machine Learning and puts API Management in front of it. | 45 minutes | about 20 cents |
| [Reach a closed storage account through a private endpoint](storage-private-endpoint/) | Publishes two HTTP functions that write and read the files of a storage account closed to the internet, through a private endpoint. | 10 minutes | less than 1 cent |
| [Release a model only after a test](machine-learning-release/) | Trains a small neural network on Azure Machine Learning and releases it on an endpoint without touching the version in use. | 1 hour and 20 minutes | about 65 cents |
| [Release a new version of a model gradually](machine-learning-gradual-rollout/) | Puts two versions of a small model on the same Azure Machine Learning endpoint and moves the traffic to the new one step by step: first a copy of the requests, then 10% of them, then all. | 1 hour and 10 minutes | about 45 cents |
| [Retrain a model when new data arrives](machine-learning-retraining/) | Uploads a CSV file to storage and lets Azure do the rest: the new file starts a pipeline, the pipeline trains a small neural network and registers it only if it is more accurate than the model in use. | 40 minutes | about 25 cents |
| [Search for the best hyperparameters](machine-learning-hyperparameters/) | Trains the same small neural network on Azure Machine Learning with many combinations of neurons, epochs and learning rate, and keeps the most accurate model. | 55 minutes | about 45 cents |
| [Trace every call to a model](machine-learning-tracing/) | An ASP.NET Core API calls a small model on Azure Machine Learning and sends traces and metrics to Application Insights with OpenTelemetry. | 50 minutes | about 20 cents |
| [Train a model with a pipeline](machine-learning-pipeline/) | Splits the training of a small neural network into three steps that Azure Machine Learning runs in order: data preparation, training, evaluation. | 40 minutes | about 25 cents |
| [Train a neural network and call it](machine-learning-first-network/) | Trains a small PyTorch network on Azure Machine Learning twice, with different settings, and deploys the better one. | 1 hour and 10 minutes | about 50 cents |
| [Two readers share an Event Hub](event-hubs-partitions/) | Sends orders to an Event Hub with 4 partitions and reads them with two processes that share the work. | 15 minutes | about 4 cents |
| [Versions, soft delete and immutability on Azure Storage](storage-immutability/) | Overwrites a file on Azure Storage, deletes it, deletes its container, and recovers it every time. | 5 minutes | less than 1 cent |

All the examples are in the [main page](../README.md).
