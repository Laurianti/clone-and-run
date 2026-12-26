import argparse
import os

from sklearn.datasets import load_iris
from sklearn.model_selection import train_test_split

parser = argparse.ArgumentParser()
parser.add_argument("--test_size", type=float, default=0.3)
parser.add_argument("--train_data", type=str)
parser.add_argument("--test_data", type=str)
args = parser.parse_args()

iris = load_iris(as_frame=True)
columns = ["sepal_length", "sepal_width", "petal_length", "petal_width"]
data = iris.data.set_axis(columns, axis=1).astype("float32")
data["species"] = iris.target
train, test = train_test_split(data, test_size=args.test_size, random_state=42, stratify=data["species"])

train.to_csv(os.path.join(args.train_data, "train.csv"), index=False)
test.to_csv(os.path.join(args.test_data, "test.csv"), index=False)
print(f"train: {len(train)} flowers, test: {len(test)} flowers")
