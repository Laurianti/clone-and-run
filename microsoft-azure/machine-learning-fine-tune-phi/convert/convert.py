"""Merges the adapter into Phi-4-mini-instruct and converts the model to 4-bit ONNX for the CPU."""
import argparse
import gc
import resource
import runpy
import sys

import torch
from peft import PeftModel
from transformers import AutoModelForCausalLM, AutoTokenizer

parser = argparse.ArgumentParser()
parser.add_argument("--adapter")
parser.add_argument("--output")
args = parser.parse_args()

base = AutoModelForCausalLM.from_pretrained("microsoft/Phi-4-mini-instruct", dtype=torch.float16)
PeftModel.from_pretrained(base, args.adapter).merge_and_unload().save_pretrained("/tmp/merged")
AutoTokenizer.from_pretrained(args.adapter).save_pretrained("/tmp/merged")
del base
gc.collect()  # the conversion needs the memory
print("adapter merged", flush=True)

# The converter loads the model without asking for a precision and gets float32, twice the memory:
# this makes it load the model in float16, as it was saved.
from_pretrained = AutoModelForCausalLM.from_pretrained.__func__
AutoModelForCausalLM.from_pretrained = classmethod(
    lambda cls, *values, **options: from_pretrained(cls, *values, **{"dtype": torch.float16, **options}))

sys.argv = ["builder", "-i", "/tmp/merged", "-o", args.output, "-p", "int4", "-e", "cpu", "-c", "/tmp/cache"]
runpy.run_module("onnxruntime_genai.models.builder", run_name="__main__")
memory = resource.getrusage(resource.RUSAGE_SELF).ru_maxrss / 2**20
print(f"model converted, {memory:.1f} GB of memory", flush=True)
