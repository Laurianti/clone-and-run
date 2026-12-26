using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using TorchSharp;
using static TorchSharp.torch;

// On a Mac, PyTorch looks for this library only where Homebrew installs it. The package has a copy: load that one first.
// Remove this when TorchSharp does it: https://github.com/dotnet/TorchSharp/pull/1590
if (OperatingSystem.IsMacOS()) NativeLibrary.Load("omp", typeof(Program).Assembly, null);

torch.manual_seed(42);
switch (args)
{
    case ["samples"]: Samples(); return 0;
    case ["train"]: Train(); return 0;
    case ["use", _, ..]: Use(args[1..]); return 0;
    default:
        Console.Error.WriteLine("Usage: dotnet run --project dotnet -- samples | train | use \"December 21, 2026\" ...");
        return 1;
}

static void Samples()
{
    var r = new Random(1);
    for (int i = 0; i < 12; i++)
    {
        DateOnly d = Dates.Day(r.Next(Dates.Count));
        Console.WriteLine($"{Dates.Write(d, r),-30} {Dates.Iso(d)}");
    }
}

static void Train()
{
    // One date in ten never appears in training, in any form: it measures the model on dates never seen.
    var split = new Random(7);
    int[] all = Enumerable.Range(0, Dates.Count).OrderBy(_ => split.Next()).ToArray();
    int[] validation = all[..(Dates.Count / 10)], training = all[(Dates.Count / 10)..];
    (Tensor vx, Tensor vy) = Batch(validation, 2000, new Random(8));

    var model = new DateModel();
    const int steps = 2000;
    var optimizer = optim.AdamW(model.parameters(), lr: 1e-3);
    var schedule = optim.lr_scheduler.CosineAnnealingLR(optimizer, steps);   // the rate falls to 0 by the end
    var r = new Random(9);
    var clock = Stopwatch.StartNew();
    for (int step = 1; step <= steps; step++)
    {
        using var scope = NewDisposeScope();
        model.train();
        (Tensor x, Tensor y) = Batch(training, 128, r);
        Tensor loss = Loss(model.call(x), y);
        optimizer.zero_grad();
        loss.backward();
        optimizer.step();
        schedule.step();
        if (step % 250 == 0)
        {
            model.eval();
            using var noGrad = no_grad();
            Tensor logits = model.call(vx);
            Console.WriteLine($"step {step,4}  loss {loss.item<float>():F4}  " +
                $"validation loss {Loss(logits, vy).item<float>():F4}  exact {Exact(logits, vy),6:P1}  {clock.Elapsed:mm\\:ss}");
        }
    }
    model.save("model.dat");
    Console.WriteLine($"model.dat saved, {model.parameters().Sum(p => p.numel()):N0} parameters");
}

static void Use(string[] texts)
{
    var model = new DateModel();
    model.load("model.dat");
    model.eval();
    using var noGrad = no_grad();
    foreach (string text in texts)
    {
        // The model reads at most 28 characters, all in the vocabulary.
        if (text.Length > Tokens.Input || !text.All(Tokens.Known))
        {
            Console.WriteLine($"{text,-30} unreadable: over {Tokens.Input} characters or outside Chars");
            continue;
        }
        // The answer is generated one character at a time, each time adding the most likely one.
        List<long> tokens = Tokens.Prompt(text);
        string answer = "";
        while (answer.Length < 10)
        {
            using var scope = NewDisposeScope();
            long next = model.call(tensor(tokens.ToArray()).unsqueeze(0))[0, -1].argmax().item<long>();
            if (next < 3) break;
            tokens.Add(next);
            answer += Tokens.Char(next);
        }
        // The model does not know the calendar: the answer is checked before it is used.
        bool exists = DateOnly.TryParseExact(answer, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
        Console.WriteLine($"{text,-30} {answer}{(exists ? "" : "  not an existing date")}");
    }
}

// x is the sequence without its last token. y is the token that follows each position, only from the
// separator on, where the answer is predicted (the 10 characters and the end); elsewhere -1, which the loss ignores.
static (Tensor x, Tensor y) Batch(int[] days, int size, Random r)
{
    var xs = new long[size, Tokens.Length - 1];
    var ys = new long[size, Tokens.Length - 1];
    for (int i = 0; i < size; i++)
    {
        DateOnly d = Dates.Day(days[r.Next(days.Length)]);
        string text = Dates.Write(d, r);
        long[] tokens = Tokens.Encode(text, Dates.Iso(d));
        for (int t = 0; t < Tokens.Length - 1; t++)
        {
            xs[i, t] = tokens[t];
            ys[i, t] = t >= Tokens.Input ? tokens[t + 1] : -1;
        }
    }
    return (tensor(xs), tensor(ys));
}

static Tensor Loss(Tensor logits, Tensor y) =>
    nn.functional.cross_entropy(logits.reshape(-1, logits.shape[2]), y.reshape(-1), ignore_index: -1);

// A date counts as right only if all 11 predictions are right. Each is made with the right characters
// before it, so this is also the share of dates that generation one character at a time gets right.
static double Exact(Tensor logits, Tensor y)
{
    Tensor wrong = logits.argmax(2).ne(y).logical_and(y.ne(-1)).any(1);
    return 1 - wrong.to_type(ScalarType.Float32).mean().item<float>();
}
