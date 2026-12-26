using System.ClientModel.Primitives;
using Azure.Identity;
using OpenAI;
using OpenAI.Chat;

#pragma warning disable OPENAI001 // signing in without a key is marked experimental in the package

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: dotnet run --project dotnet/Classify -- <endpoint>");
    return 1;
}

BearerTokenPolicy signIn = new(new DefaultAzureCredential(), "https://ai.azure.com/.default");
ChatClient model = new("classify-requests", signIn, new OpenAIClientOptions
{
    Endpoint = new Uri(args[0]),
    // A new model can take ten minutes to give its first answer: short waits, many tries.
    NetworkTimeout = TimeSpan.FromSeconds(30),
    RetryPolicy = new ClientRetryPolicy(maxRetries: 10),
});

// None of these is in the training file.
string[] requests =
[
    "The card payment fails and the subscription expires today.",
    "Do you have a phone number for support?",
    "The parcel arrived wet and the box is broken, but the contents look fine.",
];

foreach (string request in requests)
{
    ChatCompletion completion = await model.CompleteChatAsync(
        new SystemChatMessage("Classify the customer request in JSON."), // the same words as in the training file
        new UserChatMessage(request));

    // The model opens with its reasoning, empty here because the examples have none.
    string answer = completion.Content[0].Text.Split("</think>")[^1].Trim();
    Console.WriteLine($"{request}\n  -> {answer}\n");
}

return 0;
