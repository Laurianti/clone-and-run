using System.ClientModel.Primitives;
using System.ComponentModel;
using System.Text;
using Azure.Identity;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using OpenAI;
using OpenAI.Chat;

#pragma warning disable OPENAI001 // signing in without a key is marked experimental in the package

if (args.Length == 0)
{
    Console.Error.WriteLine("Usage: dotnet run --project dotnet -- <endpoint> [question]");
    return 1;
}

const string deployment = "gpt-5-mini";
Uri endpoint = new(args[0]);
string question = args.Length > 1
    ? string.Join(' ', args[1..])
    : "How many monitors are left, and how much do two of them cost?";

BearerTokenPolicy signIn = new(new DefaultAzureCredential(), "https://ai.azure.com/.default");
ChatClient chat = new(deployment, signIn, new OpenAIClientOptions { Endpoint = endpoint });

AIAgent agent = chat.AsAIAgent(
    instructions: "You answer questions about the shop stock. "
                + "Always use the GetStock tool: never guess quantities or prices.",
    name: "ShopAssistant",
    tools: [AIFunctionFactory.Create(Shop.GetStock)]);

Console.OutputEncoding = Encoding.UTF8; // the Windows console cannot print the euro sign otherwise
Console.WriteLine($"Question: {question}\n");

AgentResponse answer = await agent.RunAsync(question);

Console.WriteLine($"\nAnswer: {answer.Text}");
return 0;

static class Shop
{
    static readonly Dictionary<string, (int Stock, decimal Price)> Items =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["Keyboard"] = (12, 49.90m),
            ["Monitor"] = (3, 199.00m),
            ["Network cable"] = (40, 7.50m),
        };

    [Description("Returns how many pieces of an item are in stock and the price of one piece, in euro.")]
    public static string GetStock([Description("The item name, for example Monitor")] string item)
    {
        Console.WriteLine($"  [tool] GetStock(\"{item}\")");
        return Items.TryGetValue(item, out var i)
            ? $"{i.Stock} in stock, {i.Price:0.00} euro each"
            : $"No item called {item}";
    }
}
