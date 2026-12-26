import argparse
import os

import mlflow
import mlflow.pytorch
import pandas as pd
import torch
from mlflow.models import ModelSignature
from mlflow.types import ColSpec, Schema
from torch import nn

parser = argparse.ArgumentParser()
parser.add_argument("--train_data", type=str)
parser.add_argument("--epochs", type=int, default=200)
parser.add_argument("--hidden", type=int, default=8)
parser.add_argument("--lr", type=float, default=0.01)
parser.add_argument("--model", type=str)
args = parser.parse_args()

train = pd.read_csv(os.path.join(args.train_data, "train.csv"))
x_train = torch.tensor(train.drop(columns="species").values, dtype=torch.float32)
y_train = torch.tensor(train["species"].values, dtype=torch.long)

torch.manual_seed(42)
network = nn.Sequential(nn.Linear(4, args.hidden), nn.ReLU(), nn.Linear(args.hidden, 3))
optimizer = torch.optim.Adam(network.parameters(), lr=args.lr)
loss_function = nn.CrossEntropyLoss()

mlflow.log_params({"epochs": args.epochs, "hidden": args.hidden, "lr": args.lr})

for epoch in range(args.epochs):
    optimizer.zero_grad()
    loss = loss_function(network(x_train), y_train)
    loss.backward()
    optimizer.step()
    if epoch % 10 == 0:
        mlflow.log_metric("loss", loss.item(), step=epoch)

model = nn.Sequential(network, nn.Softmax(dim=1)).eval()
columns = ["sepal_length", "sepal_width", "petal_length", "petal_width"]
signature = ModelSignature(
    inputs=Schema([ColSpec("double", name) for name in columns]),
    outputs=Schema([ColSpec("float", str(species)) for species in range(3)]))
requirements = [
    f"mlflow=={mlflow.__version__}",
    f"torch=={torch.__version__.split('+')[0]}",
    "cloudpickle",
    "pandas<3",
    "azureml-ai-monitoring",
]
mlflow.pytorch.save_model(model, args.model, signature=signature,
                          serialization_format="pickle", pip_requirements=requirements)
print(f"model saved, last loss: {loss.item():.4f}")
