# Train a small transformer in C#

Trains a small transformer on your computer with [TorchSharp](https://github.com/dotnet/TorchSharp), without the cloud and without Python. The model reads a date in free form, in English or in Italian, and rewrites it as `yyyy-MM-dd`.

- **Time:** 3 minutes
- **Cost:** nothing
- **Guide:** [A small transformer written and trained in C# on the PC, with TorchSharp](https://www.extranetsrl.it/en/blog/transformer-torchsharp-dotnet/)

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download) or later. On Windows you also need the [Visual C++ Redistributable](https://learn.microsoft.com/cpp/windows/latest-supported-vc-redist) for x64. A Mac must have an Apple processor, M1 or later, and macOS 15 or later.

## Run it

```bash
git clone https://github.com/Laurianti/clone-and-run.git
cd clone-and-run
dotnet run start.cs transformer-torchsharp
```

The last command trains the model, uses it and, when you press Enter, deletes everything. It uses the commands below: you can also copy them one at a time from this folder, in Bash or in PowerShell 7.

## 1. Look at the training data

```bash
dotnet run --project dotnet -- samples
```

The first build downloads about 110 MB of packages. Then the program writes twelve examples: on the left what the model reads, on the right the answer it must give.

```text
June 28, 2015                  2015-06-28
Dec 23, 2044                   2044-12-23
Monday, 12 December 1966       1966-12-12
2005-08-18                     2005-08-18
19 ago. 2030                   2030-08-19
```

## 2. Train the model

```bash
dotnet run --project dotnet -- train
```

On a 14-core processor the training takes about two minutes. `exact` is the share of dates rewritten without a single wrong character. It is measured on dates that are not in the training data:

```text
step  250  loss 0.1182  validation loss 0.1067  exact  77.5%  00:14
step  500  loss 0.0114  validation loss 0.0166  exact  95.3%  00:26
...
step 2000  loss 0.0006  validation loss 0.0007  exact 100.0%  01:32
model.dat saved, 111,944 parameters
```

## 3. Rewrite dates

```bash
dotnet run --project dotnet -- use "December 21, 2026" "Wednesday, 30 September 2026" "7/3/75" "21 dic. 2026" "31/02/2026"
```

```text
December 21, 2026              2026-12-21
Wednesday, 30 September 2026   2026-09-30
7/3/75                         1975-03-07
21 dic. 2026                   2026-12-21
31/02/2026                     2026-02-31  not an existing date
```

## 4. Delete everything

```bash
rm -r dotnet/bin
rm -r dotnet/obj
rm model.dat
```

The packages stay in the NuGet cache, the `.nuget/packages` folder in your home folder. On Windows they take about 490 MB, most of it in `libtorch-cpu-win-x64`.

## How it works

- [Dates.cs](dotnet/Dates.cs) writes the training data: every day from 1950 to 2049, in 13 forms. One day in ten is kept out of the training, to measure the model on dates it has never seen.
- [Model.cs](dotnet/Model.cs) is a language model in small: it reads the characters so far and predicts the next one.
- [Program.cs](dotnet/Program.cs) builds the answer one character at a time. The model does not know the calendar, so the program checks that the date exists.
- The project references the PyTorch engine of the operating system you build on, so you download one engine and not three.
