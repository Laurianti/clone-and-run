using System.Globalization;

// The date model computed by hand, with arrays of numbers only: no TorchSharp, so it also runs in the browser.
// It reads model.dat as TorchSharp saves it.
public sealed class TinyTransformer
{
    const int Dim = 64, Heads = 4, HeadDim = Dim / Heads, Layers = 2;
    readonly Dictionary<string, float[]> w = [];

    public TinyTransformer(byte[] modelDat)
    {
        // Number of matrices; for each: name, type (6 = float32), number of dimensions, dimensions, numbers.
        using var r = new BinaryReader(new MemoryStream(modelDat));
        long count = Number(r);
        for (long i = 0; i < count; i++)
        {
            string name = r.ReadString();
            if (Number(r) != 6) throw new InvalidDataException($"{name} is not float32");
            long size = 1, dims = Number(r);
            for (long d = 0; d < dims; d++) size *= Number(r);
            var values = new float[size];
            Buffer.BlockCopy(r.ReadBytes((int)size * 4), 0, values, 0, (int)size * 4);
            w[name] = values;
        }
    }

    // Integers are written 7 bits at a time; the high bit says that another byte follows.
    static long Number(BinaryReader r)
    {
        long value = 0;
        int shift = 0;
        byte b;
        do { b = r.ReadByte(); value |= (long)(b & 0x7F) << shift; shift += 7; } while (b >= 0x80);
        return value;
    }

    // Rewrites a date as yyyy-MM-dd; null if the model cannot read it.
    public string? Rewrite(string text)
    {
        if (text.Length > Tokens.Input || !text.All(Tokens.Known)) return null;
        // Keys and values of the positions already read, layer by layer: each new position only adds its own.
        var keys = new List<float[]>[Layers];
        var values = new List<float[]>[Layers];
        for (int l = 0; l < Layers; l++) { keys[l] = []; values[l] = []; }

        List<long> tokens = Tokens.Prompt(text);
        float[] logits = [];
        for (int t = 0; t < tokens.Count; t++) logits = Step(tokens[t], t, keys, values);
        string answer = "";
        while (answer.Length < 10)
        {
            int next = Array.IndexOf(logits, logits.Max());
            if (next < 3) break;
            answer += Tokens.Char(next);
            logits = Step(next, tokens.Count + answer.Length - 1, keys, values);
        }
        return answer;
    }

    // One position through the whole model: returns the scores of the next character.
    float[] Step(long token, int position, List<float[]>[] keys, List<float[]>[] values)
    {
        var x = new float[Dim];
        for (int i = 0; i < Dim; i++)
            x[i] = w["chars.weight"][token * Dim + i] + w["positions.weight"][position * Dim + i];

        for (int l = 0; l < Layers; l++)
        {
            string b = $"blocks.{l}.";
            float[] qkv = Linear(Norm(x, b + "norm1"), b + "qkv");
            float[] q = qkv[..Dim];
            keys[l].Add(qkv[Dim..(2 * Dim)]);
            values[l].Add(qkv[(2 * Dim)..]);

            // Attention: each head compares its query with the keys of this and the previous positions.
            var y = new float[Dim];
            for (int h = 0; h < Heads; h++)
            {
                int o = h * HeadDim;
                var scores = new float[keys[l].Count];
                for (int j = 0; j < scores.Length; j++)
                {
                    float dot = 0;
                    for (int i = 0; i < HeadDim; i++) dot += q[o + i] * keys[l][j][o + i];
                    scores[j] = dot / MathF.Sqrt(HeadDim);
                }
                float[] p = Softmax(scores);
                for (int j = 0; j < p.Length; j++)
                    for (int i = 0; i < HeadDim; i++) y[o + i] += p[j] * values[l][j][o + i];
            }
            Add(x, Linear(y, b + "proj"));

            float[] up = Linear(Norm(x, b + "norm2"), b + "up");
            for (int i = 0; i < up.Length; i++) up[i] = Gelu(up[i]);
            Add(x, Linear(up, b + "down"));
        }
        return Linear(Norm(x, "norm"), "head");
    }

    // weight has one row per output: out = weight × in + bias.
    float[] Linear(float[] input, string name)
    {
        float[] weight = w[name + ".weight"], bias = w[name + ".bias"];
        var output = new float[bias.Length];
        for (int o = 0; o < output.Length; o++)
        {
            float sum = bias[o];
            for (int i = 0; i < input.Length; i++) sum += weight[o * input.Length + i] * input[i];
            output[o] = sum;
        }
        return output;
    }

    // Mean 0 and variance 1, then the learned scale and shift.
    float[] Norm(float[] x, string name)
    {
        float mean = x.Average(), variance = x.Select(v => (v - mean) * (v - mean)).Average();
        float[] scale = w[name + ".weight"], shift = w[name + ".bias"];
        return [.. x.Select((v, i) => (v - mean) / MathF.Sqrt(variance + 1e-5f) * scale[i] + shift[i])];
    }

    static float[] Softmax(float[] s)
    {
        float max = s.Max();
        float[] e = [.. s.Select(v => MathF.Exp(v - max))];
        float sum = e.Sum();
        return [.. e.Select(v => v / sum)];
    }

    static void Add(float[] x, float[] y) { for (int i = 0; i < x.Length; i++) x[i] += y[i]; }

    // GELU as in TorchSharp: x * Φ(x), with the error function computed by the Abramowitz-Stegun formula.
    static float Gelu(float x) => 0.5f * x * (1 + Erf(x / MathF.Sqrt(2)));

    static float Erf(float x)
    {
        float t = 1 / (1 + 0.3275911f * MathF.Abs(x));
        float y = 1 - (((((1.061405429f * t - 1.453152027f) * t) + 1.421413741f) * t - 0.284496736f) * t + 0.254829592f) * t * MathF.Exp(-x * x);
        return x >= 0 ? y : -y;
    }

    public static bool Exists(string answer) =>
        DateOnly.TryParseExact(answer, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
}
