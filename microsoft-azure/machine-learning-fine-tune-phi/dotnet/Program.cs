using System.Diagnostics;
using System.Text.Json;
using Microsoft.ML.OnnxRuntimeGenAI;

if (args.Length != 2)
{
    Console.Error.WriteLine("Usage: dotnet run --project dotnet -- <model folder> <requests file>");
    return 1;
}

Stopwatch clock = Stopwatch.StartNew();
using Model model = new(args[0]);
using Tokenizer tokenizer = new(model);
Console.WriteLine($"Model loaded in {clock.Elapsed.TotalSeconds:F1} s");

// Each line of the file is a conversation: the system message, the request and the expected answer.
string[] lines = File.ReadAllLines(args[1]);
int right = 0;
foreach (string line in lines)
{
    JsonElement messages = JsonDocument.Parse(line).RootElement.GetProperty("messages");
    string system = messages[0].GetProperty("content").GetString()!;
    string request = messages[1].GetProperty("content").GetString()!;
    string expected = messages[2].GetProperty("content").GetString()!;

    clock.Restart();
    using Sequences prompt = tokenizer.Encode($"<|system|>{system}<|end|><|user|>{request}<|end|><|assistant|>");
    using GeneratorParams parameters = new(model);
    parameters.SetSearchOption("max_length", 256);
    using Generator generator = new(model, parameters);
    generator.AppendTokenSequences(prompt);
    int promptLength = generator.GetSequence(0).Length;
    while (!generator.IsDone())
    {
        generator.GenerateNextToken();
    }
    string answer = tokenizer.Decode(generator.GetSequence(0)[promptLength..]).Trim();

    bool isRight = AreEqual(answer, expected);
    if (isRight)
    {
        right++;
    }
    Console.WriteLine($"{(isRight ? "OK" : "NO")} {clock.Elapsed.TotalSeconds,4:F1} s  {request}");
    Console.WriteLine($"           {answer}");
}
Console.WriteLine($"{right} right answers out of {lines.Length}");
return 0;

static bool AreEqual(string answer, string expected)
{
    try
    {
        return JsonElement.DeepEquals(JsonDocument.Parse(answer).RootElement, JsonDocument.Parse(expected).RootElement);
    }
    catch (JsonException)
    {
        return false;
    }
}
