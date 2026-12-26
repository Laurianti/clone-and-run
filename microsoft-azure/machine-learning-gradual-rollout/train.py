import argparse
import shutil

import mlflow
import mlflow.sklearn
import pandas as pd
import sklearn
import skops
from mlflow.models import infer_signature
from sklearn.datasets import load_iris
from sklearn.linear_model import LogisticRegression
from sklearn.model_selection import train_test_split

parser = argparse.ArgumentParser()
parser.add_argument("--iterations", type=int, required=True)
parser.add_argument("--output", required=True)
args = parser.parse_args()

# 150 flowers, four measures each, three species
iris = load_iris(as_frame=True)
features = iris.data.set_axis(["sepal_length", "sepal_width", "petal_length", "petal_width"], axis=1)
x_train, x_test, y_train, y_test = train_test_split(
    features, iris.target, test_size=0.3, random_state=42, stratify=iris.target)

model = LogisticRegression(max_iter=args.iterations).fit(x_train, y_train)
print(f"accuracy: {model.score(x_test, y_test):.4f}")

# what Azure installs in the image that runs the model
requirements = [
    f"mlflow=={mlflow.__version__}",
    f"scikit-learn=={sklearn.__version__}",
    f"skops=={skops.__version__}",
    f"pandas=={pd.__version__}",
    "azureml-ai-monitoring",  # the scoring script that Azure writes imports it
]
shutil.rmtree(args.output, ignore_errors=True)
mlflow.sklearn.save_model(
    model, args.output, pyfunc_predict_fn="predict_proba", pip_requirements=requirements,
    signature=infer_signature(x_test, model.predict_proba(x_test)))
