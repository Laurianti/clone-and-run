import argparse
import os

import mlflow
import pandas as pd
from mlflow.tracking import MlflowClient

parser = argparse.ArgumentParser()
parser.add_argument("--model", type=str)
parser.add_argument("--test_data", type=str)
parser.add_argument("--min_accuracy", type=float, default=0.9)
parser.add_argument("--model_name", type=str, default="iris-model")
args = parser.parse_args()

test = pd.read_csv(os.path.join(args.test_data, "test.csv"))
model = mlflow.pyfunc.load_model(args.model)
probabilities = model.predict(test.drop(columns="species"))
accuracy = float((probabilities.values.argmax(axis=1) == test["species"].values).mean())
mlflow.log_metric("accuracy", accuracy)
print(f"accuracy: {accuracy:.4f}, minimum: {args.min_accuracy}")

if accuracy >= args.min_accuracy:
    mlflow.log_artifacts(args.model, artifact_path="model")
    version = mlflow.register_model(mlflow.get_artifact_uri("model"), args.model_name)
    registered = f"{args.model_name}:{version.version}"
else:
    registered = "no"
print(f"registered: {registered}")

# the outcome goes on the whole pipeline: whoever starts it reads it there
pipeline = os.environ["AZUREML_ROOT_RUN_ID"]
MlflowClient().set_tag(pipeline, "accuracy", f"{accuracy:.4f}")
MlflowClient().set_tag(pipeline, "registered", registered)
