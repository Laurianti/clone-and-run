"""Trains a LoRA adapter for Phi-4-mini-instruct on a T4 GPU (16 GB, half precision)."""
import argparse
import json
import math
import os
import time

import mlflow
import torch
from peft import LoraConfig, get_peft_model
from transformers import AutoModelForCausalLM, AutoTokenizer

MODEL = "microsoft/Phi-4-mini-instruct"

parser = argparse.ArgumentParser()
parser.add_argument("--data")
parser.add_argument("--output")
parser.add_argument("--epochs", type=int, default=3)
parser.add_argument("--learning_rate", type=float, default=2e-4)
parser.add_argument("--rank", type=int, default=16)
args = parser.parse_args()
torch.manual_seed(42)


def log(name, value, step=None):
    print(f"{name} = {value:.3f}" + ("" if step is None else f" (step {step})"), flush=True)
    mlflow.log_metric(name, value, step=step)


def read(name):
    with open(os.path.join(args.data, name), encoding="utf-8") as file:
        return [json.loads(line)["messages"] for line in file]


training = read("training.jsonl")
validation = read("validation.jsonl")

# The T4 does not handle bfloat16, the format of the published weights.
tokenizer = AutoTokenizer.from_pretrained(MODEL)
model = AutoModelForCausalLM.from_pretrained(MODEL, dtype=torch.float16, device_map={"": 0}, attn_implementation="sdpa")


def answer(messages):
    ids = tokenizer.apply_chat_template(messages[:-1], add_generation_prompt=True, return_tensors="pt", return_dict=False).to(0)
    with torch.no_grad():
        generated = model.generate(ids, attention_mask=torch.ones_like(ids), max_new_tokens=40, do_sample=False)
    return tokenizer.decode(generated[0, ids.shape[1]:], skip_special_tokens=True).strip()


def is_right(text, expected):
    try:
        return json.loads(text) == json.loads(expected)
    except json.JSONDecodeError:
        return False


def test(name):
    """Asks the validation requests and counts the answers equal to the expected ones."""
    model.eval()
    right = 0
    for messages in validation:
        text = answer(messages)
        ok = is_right(text, messages[-1]["content"])
        right += ok
        print(f"[{name}] {'OK' if ok else 'NO'}  {messages[-2]['content']}  ->  {text!a}", flush=True)
    log(f"{name}_accuracy", right / len(validation))


test("base")


def example(messages):
    """The tokens of a conversation. The loss skips the labels at -100: only the answer counts."""
    prompt = tokenizer.apply_chat_template(messages[:-1], add_generation_prompt=True, tokenize=False)
    prompt_ids = tokenizer(prompt, add_special_tokens=False)["input_ids"]
    answer_ids = tokenizer(messages[-1]["content"] + "<|end|>", add_special_tokens=False)["input_ids"]
    return torch.tensor([prompt_ids + answer_ids]).to(0), torch.tensor([[-100] * len(prompt_ids) + answer_ids]).to(0)


def loss_of(messages):
    ids, labels = example(messages)
    with torch.autocast("cuda", dtype=torch.float16):
        return model(input_ids=ids, labels=labels).loss


model.gradient_checkpointing_enable()
model.enable_input_require_grads()
model = get_peft_model(model, LoraConfig(
    r=args.rank, lora_alpha=2 * args.rank, lora_dropout=0.05, task_type="CAUSAL_LM",
    target_modules=["qkv_proj", "o_proj", "gate_up_proj", "down_proj"]))
model.print_trainable_parameters()
adapter = [parameter for parameter in model.parameters() if parameter.requires_grad]
for parameter in adapter:
    parameter.data = parameter.data.float()

BATCH = 4
steps = math.ceil(len(training) / BATCH) * args.epochs
optimizer = torch.optim.AdamW(adapter, lr=args.learning_rate)
schedule = torch.optim.lr_scheduler.LambdaLR(optimizer, lambda step: 1 - step / steps)
scaler = torch.amp.GradScaler("cuda")
order = torch.Generator().manual_seed(42)

start = time.time()
step = 0
for epoch in range(args.epochs):
    model.train()
    for batch in torch.randperm(len(training), generator=order).split(BATCH):
        total = 0
        for index in batch.tolist():
            loss = loss_of(training[index]) / len(batch)
            scaler.scale(loss).backward()
            total += loss.item()
        scaler.step(optimizer)
        scaler.update()
        optimizer.zero_grad()
        schedule.step()
        step += 1
        log("train_loss", total, step)
    model.eval()
    with torch.no_grad():
        log("validation_loss", sum(loss_of(messages).item() for messages in validation) / len(validation), epoch + 1)
print(f"trained in {time.time() - start:.0f} s, {torch.cuda.max_memory_allocated() / 2**30:.1f} GB of GPU memory", flush=True)

for parameter in adapter:
    parameter.data = parameter.data.half()
test("tuned")

model.save_pretrained(args.output)
tokenizer.save_pretrained(args.output)
