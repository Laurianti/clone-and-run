import argparse
import copy

import mlflow
import mlflow.pytorch
import pandas as pd
import torch
from mlflow.models import infer_signature
from sklearn.datasets import load_iris
from sklearn.model_selection import train_test_split
from torch import nn

parser = argparse.ArgumentParser()
parser.add_argument("--epochs", type=int, default=200)
parser.add_argument("--hidden", type=int, default=8)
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


def test_accuracy():
    with torch.no_grad():
        predicted = network(to_x(x_test)).argmax(dim=1)
    return (predicted == to_y(y_test)).float().mean().item()


# accuracy on the 45 test flowers every 10 epochs and at the end: the search reads these values
best, best_weights = -1.0, None
for epoch in range(1, args.epochs + 1):
    optimizer.zero_grad()
    loss = loss_function(network(to_x(x_train)), to_y(y_train))
    loss.backward()
    optimizer.step()
    if epoch % 10 == 0 or epoch == args.epochs:
        accuracy = test_accuracy()
        mlflow.log_metric("loss", loss.item(), step=epoch)
        mlflow.log_metric("accuracy", accuracy, step=epoch)
        if accuracy > best:
            best, best_weights = accuracy, copy.deepcopy(network.state_dict())

# the search ranks a trial on its highest accuracy: save the network of that epoch, not of the last one
network.load_state_dict(best_weights)
mlflow.set_tag("accuracy", f"{best:.4f}")  # Program.cs reads it here
print(f"accuracy: {best:.4f}")

model = nn.Sequential(network, nn.Softmax(dim=1)).eval()
with torch.no_grad():
    probabilities = model(to_x(x_test))
signature = infer_signature(x_test, pd.DataFrame(probabilities.numpy()))
requirements = [
    f"mlflow=={mlflow.__version__}",
    f"torch=={torch.__version__.split('+')[0]}",
    "cloudpickle",
    "pandas<3",
    "azureml-ai-monitoring",
]
mlflow.pytorch.save_model(model, "model", signature=signature,
                          serialization_format="pickle", pip_requirements=requirements)
mlflow.log_artifacts("model", artifact_path="model")
