import argparse

import mlflow
import mlflow.pytorch
import pandas as pd
import torch
from mlflow.models import infer_signature
from sklearn.datasets import load_iris
from sklearn.model_selection import train_test_split
from torch import nn

parser = argparse.ArgumentParser()
parser.add_argument("--hidden", type=int, default=8)
parser.add_argument("--epochs", type=int, default=200)
parser.add_argument("--lr", type=float, default=0.01)
args = parser.parse_args()

iris = load_iris(as_frame=True)
columns = ["sepal_length", "sepal_width", "petal_length", "petal_width"]
features = iris.data.set_axis(columns, axis=1).astype("float32")
x_train, x_test, y_train, y_test = train_test_split(
    features, iris.target, test_size=0.3, random_state=42, stratify=iris.target)

to_x = lambda frame: torch.tensor(frame.values, dtype=torch.float32)
to_y = lambda series: torch.tensor(series.values, dtype=torch.long)

torch.manual_seed(42)
network = nn.Sequential(nn.Linear(4, args.hidden), nn.ReLU(), nn.Linear(args.hidden, 3))
optimizer = torch.optim.Adam(network.parameters(), lr=args.lr)
loss_function = nn.CrossEntropyLoss()

mlflow.log_params(vars(args))

for epoch in range(args.epochs):
    optimizer.zero_grad()
    loss = loss_function(network(to_x(x_train)), to_y(y_train))
    loss.backward()
    optimizer.step()
    if epoch % 10 == 0:
        mlflow.log_metric("loss", loss.item(), step=epoch)

model = nn.Sequential(network, nn.Softmax(dim=1)).eval()
with torch.no_grad():
    probabilities = model(to_x(x_test))
accuracy = (probabilities.argmax(dim=1) == to_y(y_test)).float().mean().item()
mlflow.log_metric("accuracy", accuracy)
mlflow.set_tag("accuracy", f"{accuracy:.4f}")  # the release program reads it here
print(f"accuracy: {accuracy:.4f}")

signature = infer_signature(x_test, pd.DataFrame(probabilities.numpy()))
requirements = [
    "--extra-index-url https://download.pytorch.org/whl/cpu",
    f"torch=={torch.__version__.split('+')[0]}+cpu",
    f"mlflow=={mlflow.__version__}",
    "cloudpickle",
    "pandas<3",
    "azureml-ai-monitoring",
]
mlflow.pytorch.save_model(model, "model", signature=signature,
                          serialization_format="pickle", pip_requirements=requirements)
mlflow.log_artifacts("model", artifact_path="model")
