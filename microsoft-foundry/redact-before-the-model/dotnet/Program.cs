using System.ClientModel.Primitives;
using System.Text;
using Azure.AI.TextAnalytics;
using Azure.Identity;
using OpenAI;
using OpenAI.Chat;

#pragma warning disable OPENAI001 // signing in without a key is marked experimental in the package

if (args.Length != 2)
{
    Console.Error.WriteLine("Usage: dotnet run --project dotnet -- <endpoint> <document>");
    return 1;
}

const string model = "gpt-5-mini";
Uri endpoint = new(args[0]);
string document = File.ReadAllText(args[1]);

// What to hide, and the name of the placeholder. What is not in this list stays readable.
Dictionary<string, string> labels = new()
{
    ["Person"] = "PERSON",
    ["Address"] = "ADDRESS",
    ["PhoneNumber"] = "PHONE",
    ["Email"] = "EMAIL",
    ["DateTime"] = "DATE",
    ["Organization"] = "COMPANY",
    ["InternationalBankingAccountNumber"] = "IBAN",
    ["UKNationalInsuranceNumber"] = "NATIONALINSURANCE",
};

DefaultAzureCredential credential = new();

// 1. The service finds the personal data.
TextAnalyticsClient client = new(endpoint, credential);
PiiEntityCollection found = await client.RecognizePiiEntitiesAsync(document, "en");

// 2. Each item becomes a placeholder. Go from the end of the text,
//    so the offsets of the remaining ones stay valid.
Dictionary<string, string> byText = [];
Dictionary<string, string> originals = [];
Dictionary<string, int> counters = [];
StringBuilder masked = new(document);

foreach (PiiEntity item in found.OrderByDescending(e => e.Offset))
{
    if (!labels.TryGetValue(item.Category.ToString(), out string? label))
    {
        continue;
    }

    if (!byText.TryGetValue(item.Text, out string? placeholder))
    {
        counters[label] = counters.GetValueOrDefault(label) + 1;
        placeholder = $"[{label}_{counters[label]}]";
        byText[item.Text] = placeholder;
        originals[placeholder] = item.Text;
    }

    masked.Remove(item.Offset, item.Length).Insert(item.Offset, placeholder);
}

string forTheModel = masked.ToString();
Console.OutputEncoding = Encoding.UTF8; // the Windows console cannot print the pound sign otherwise
Console.WriteLine($"Items replaced: {originals.Count}\n");
Console.WriteLine(forTheModel);

// 3. Only the masked text reaches the model.
BearerTokenPolicy signIn = new(credential, "https://ai.azure.com/.default");
ChatClient chat = new(
    model,
    signIn,
    new OpenAIClientOptions { Endpoint = new Uri(endpoint, "openai/v1") });

ChatCompletion answer = await chat.CompleteChatAsync(
    new SystemChatMessage(
        "Keep the placeholders in square brackets exactly as they are, "
        + "and never invent names."),
    new UserChatMessage(
        "Summarise in three lines who writes, what they ask for "
        + $"and where they want the payment.\n\n{forTheModel}"));

string answerText = answer.Content[0].Text;
Console.WriteLine("--- the model's answer ---\n");
Console.WriteLine(answerText);

// 4. The real data goes back in, here and nowhere else.
foreach ((string placeholder, string real) in originals)
{
    answerText = answerText.Replace(placeholder, real);
}

Console.WriteLine("\n--- answer with the data put back ---\n");
Console.WriteLine(answerText);
return 0;
