using Azure;
using Azure.Identity;
using Azure.Security.KeyVault.Secrets;

string? vaultUrl = args.FirstOrDefault() ?? Environment.GetEnvironmentVariable("VAULT_URL");

if (vaultUrl is null)
{
    Console.Error.WriteLine("Usage: dotnet run --project dotnet -- <key vault address>");
    return 1;
}

SecretClient secrets = new(new Uri(vaultUrl), new DefaultAzureCredential());

// on your computer: read the secret once and stop
if (args.Length > 0)
{
    Console.WriteLine(await ReadAsync());
    return 0;
}

// on Container Apps: read it at every request
var app = WebApplication.CreateBuilder(args).Build();
app.MapGet("/secret", async () =>
{
    try
    {
        return Results.Text(await ReadAsync());
    }
    catch (RequestFailedException e) when (e.Status == 403)
    {
        return Results.Text($"Refused: HTTP {e.Status}, {e.ErrorCode}", statusCode: e.Status);
    }
});
app.Run();
return 0;

// a secret is neither printed nor returned: only its length
async Task<string> ReadAsync()
{
    KeyVaultSecret secret = await secrets.GetSecretAsync("ShopPassword");
    return $"Secret read: {secret.Value.Length} characters.";
}
