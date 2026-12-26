using System.ClientModel.Primitives;
using Azure.Identity;
using OpenAI.Responses;

#pragma warning disable OPENAI001 // the Responses API is marked experimental in the package

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: dotnet run --project dotnet -- <endpoint>");
    return 1;
}

const string deployment = "gpt-5-mini";
Uri endpoint = new(args[0]);

BearerTokenPolicy signIn = new(new DefaultAzureCredential(), "https://ai.azure.com/.default");
ResponsesClient client = new(signIn, new ResponsesClientOptions { Endpoint = endpoint });

CreateResponseOptions options = new(
    deployment,
    [ResponseItem.CreateUserMessageItem("In one line: what is an Azure resource group?")]);

var response = await client.CreateResponseAsync(options);

Console.WriteLine(response.Value.GetOutputText());
return 0;
