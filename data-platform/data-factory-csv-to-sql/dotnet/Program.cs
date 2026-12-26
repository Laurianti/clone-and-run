using System.Diagnostics;
using Azure;
using Azure.Core;
using Azure.Identity;
using Azure.ResourceManager;
using Azure.ResourceManager.DataFactory;
using Azure.ResourceManager.DataFactory.Models;
using Azure.Storage.Blobs;
using Microsoft.Data.SqlClient;

if (args is not (["setup", _] or ["send", _, _]))
{
    Console.Error.WriteLine("""
        Usage: dotnet run --project dotnet -- setup <factory>
               dotnet run --project dotnet -- send <factory> <file>
        """);
    return 1;
}

DefaultAzureCredential credential = new();
DataFactoryResource factory = new ArmClient(credential)
    .GetDataFactoryResource(new ResourceIdentifier(new Uri(args[1]).AbsolutePath));
string name = factory.Id.Name; // the storage account and the SQL server have the same name

// the token of your Azure CLI sign-in, no password
AccessToken token = await credential.GetTokenAsync(new TokenRequestContext(["https://database.windows.net/.default"]));
await using SqlConnection db = new($"Server=tcp:{name}.database.windows.net,1433;Initial Catalog=orders;Encrypt=True;Connect Timeout=30")
{
    AccessToken = token.Token,
};
await db.OpenAsync();

if (args[0] == "setup")
    await Setup();
else
    await Send(args[2]);
return 0;

void Print(string line) => Console.WriteLine($"{DateTime.UtcNow:HH:mm:ss} {line}");

async Task Setup()
{
    // the factory signs in with its own identity: it can read and write the tables, nothing else
    await using SqlCommand command = new($"""
        IF OBJECT_ID('dbo.Orders') IS NULL
            CREATE TABLE dbo.Orders (
                Number INT PRIMARY KEY,
                Customer NVARCHAR(40) NOT NULL,
                Amount DECIMAL(10, 2) NOT NULL,
                LoadedAt DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME());
        IF USER_ID('{name}') IS NULL
            CREATE USER [{name}] FROM EXTERNAL PROVIDER;
        ALTER ROLE db_datareader ADD MEMBER [{name}];
        ALTER ROLE db_datawriter ADD MEMBER [{name}];
        """, db);
    await command.ExecuteNonQueryAsync();
    Print("table dbo.Orders ready, Data Factory can read and write");

    // Bicep creates the trigger but cannot start it
    DataFactoryTriggerResource trigger = await factory.GetDataFactoryTriggerAsync("new_orders_file");
    await trigger.StartAsync(WaitUntil.Completed);
    Print("trigger started: from now on every new .csv file is copied");
}

async Task Send(string file)
{
    string blob = Path.GetFileName(file);
    DateTimeOffset start = DateTimeOffset.UtcNow;
    await new BlobContainerClient(new Uri($"https://{name}.blob.core.windows.net/incoming"), credential)
        .GetBlobClient(blob).UploadAsync(file, overwrite: true);
    Print($"{blob} uploaded");
    Stopwatch clock = Stopwatch.StartNew();

    // the trigger starts one run of the pipeline for each file
    DataFactoryPipelineRunInfo? run;
    do
    {
        await Task.Delay(1000);
        run = await factory.GetPipelineRunsAsync(new RunFilterContent(start, DateTimeOffset.UtcNow.AddMinutes(1)))
            .FirstOrDefaultAsync(r => r.Parameters["fileName"] == blob && r.RunStartOn > start);
    } while (run?.RunEndOn is null);
    Print($"copy {run.Status}, {clock.Elapsed.TotalSeconds:F0} s after the upload");
    if (run.Status == "Failed")
        Console.WriteLine(run.Message);

    // one line per load: the rows that entered together have the same LoadedAt
    await using SqlCommand command = new("""
        SELECT MIN(Number), MAX(Number), COUNT(*), SUM(Amount), FORMAT(LoadedAt, 'HH:mm:ss')
        FROM dbo.Orders GROUP BY LoadedAt ORDER BY MIN(Number)
        """, db);
    await using SqlDataReader r = await command.ExecuteReaderAsync();
    while (await r.ReadAsync())
        Console.WriteLine($"in the table: orders {r.GetInt32(0)}-{r.GetInt32(1)}, {r.GetInt32(2)} rows, total {r.GetDecimal(3)}, loaded at {r.GetString(4)}");
}
