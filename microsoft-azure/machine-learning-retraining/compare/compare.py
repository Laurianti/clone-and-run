"""Measures the new model and the registered one on the same test flowers; registers the new one only if it is better."""
import argparse
import os

import mlflow
import pandas as pd
from mlflow.tracking import MlflowClient

parser = argparse.ArgumentParser()
parser.add_argument("--model", type=str)
parser.add_argument("--test_data", type=str)
parser.add_argument("--model_name", type=str, default="iris-model")
args = parser.parse_args()

test = pd.read_csv(args.test_data)
features, species = test.drop(columns="species"), test["species"].values


def accuracy(model):
    return float((model.predict(features).values.argmax(axis=1) == species).mean())


client = MlflowClient()
outcome = {}
new = accuracy(mlflow.pyfunc.load_model(args.model))
outcome["new_accuracy"] = f"{new:.4f}"
versions = client.search_model_versions(f"name='{args.model_name}'")
if versions:
    latest = max(int(v.version) for v in versions)
    current = accuracy(mlflow.pyfunc.load_model(f"models:/{args.model_name}/{latest}"))
    outcome["current_accuracy"] = f"{current:.4f}"
else:
    current = -1.0

if new > current:
    mlflow.log_artifacts(args.model, artifact_path="model")
    version = mlflow.register_model(mlflow.get_artifact_uri("model"), args.model_name)
    outcome["registered"] = f"{args.model_name}:{version.version}"
else:
    outcome["registered"] = "no"

# the outcome goes on the whole pipeline: whoever started it reads it there
for name, value in outcome.items():
    print(f"{name}: {value}")
    client.set_tag(os.environ["AZUREML_ROOT_RUN_ID"], name, value)
