using System.Diagnostics;
using Azure;
using Azure.Core;
using Azure.Identity;
using Azure.ResourceManager;
using Azure.ResourceManager.Sql;
using Azure.ResourceManager.Sql.Models;
using Microsoft.Data.SqlClient;

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: dotnet run --project dotnet -- <address of the database>");
    return 1;
}

DefaultAzureCredential credential = new();
AccessToken? token = null;
ResourceIdentifier ordersId = new(new Uri(args[0]).AbsolutePath);
SqlServerResource server = new ArmClient(credential).GetSqlServerResource(ordersId.Parent);

await Run("orders", """
    CREATE TABLE dbo.Orders (
        Number INT PRIMARY KEY,
        CreatedAt DATETIME2(3) NOT NULL DEFAULT SYSUTCDATETIME());
    """);

// one order a second, whatever happens to the database
using CancellationTokenSource stop = new();
Task writer = Write(stop.Token);
await Task.Delay(TimeSpan.FromMinutes(2));

// the mistake
await Run("orders", "DROP TABLE dbo.Orders");
DateTimeOffset mistake = DateTimeOffset.UtcNow;
Print("table dbo.Orders dropped by mistake");

// the restore leaves the damaged database alone and creates a new one next to it
DateTimeOffset moment = mistake.AddMinutes(-1);
Print($"restoring the database as it was at {moment:HH:mm:ss}");
Stopwatch clock = Stopwatch.StartNew();

SqlDatabaseData restored = new((await server.GetAsync()).Value.Data.Location)
{
    CreateMode = SqlDatabaseCreateMode.PointInTimeRestore,
    SourceDatabaseId = ordersId,
    RestorePointInTime = moment,
    HighAvailabilityReplicaCount = 0, // the default is one more replica to pay for
};
await server.GetSqlDatabases().CreateOrUpdateAsync(WaitUntil.Completed, "orders-restored", restored);
Print($"restored in {clock.Elapsed.TotalMinutes:F1} minutes, swapping the names");

// the program that writes the orders finds the restored database without being restarted
await Run("master", "ALTER DATABASE [orders] MODIFY NAME = [orders-broken]");
await Run("master", "ALTER DATABASE [orders-restored] MODIFY NAME = [orders]");
Print("orders is now the restored database");

await Task.Delay(TimeSpan.FromSeconds(30));
stop.Cancel();
await writer;
await Read();
return 0;

void Print(string line) => Console.WriteLine($"{DateTime.UtcNow:HH:mm:ss} {line}");

SqlConnection Connect(string database) => new(
    $"Server=tcp:{ordersId.Parent!.Name}.database.windows.net,1433;Initial Catalog={database};Encrypt=True;Connect Timeout=60")
{
    // the token of your Azure CLI sign-in, no password
    AccessTokenCallback = async (_, cancel) =>
    {
        if (token is not { } t || t.ExpiresOn < DateTimeOffset.UtcNow.AddMinutes(5))
            token = await credential.GetTokenAsync(new TokenRequestContext(["https://database.windows.net/.default"]), cancel);
        return new SqlAuthenticationToken(token.Value.Token, token.Value.ExpiresOn);
    }
};

async Task Run(string database, string sql)
{
    await using SqlConnection db = Connect(database);
    await db.OpenAsync();
    await using SqlCommand command = new(sql, db);
    await command.ExecuteNonQueryAsync();
}

async Task Write(CancellationToken cancel)
{
    int next = 1;
    string? lastError = null;
    while (!cancel.IsCancellationRequested)
    {
        try
        {
            await Run("orders", $"INSERT INTO dbo.Orders (Number) VALUES ({next})");
            if (lastError != null || next == 1 || next % 60 == 0)
                Print($"order {next} written");
            lastError = null;
            next++;
        }
        catch (SqlException e)
        {
            // print each new error once, then keep trying the same order every second on a new connection
            if (e.Message != lastError)
                Print($"order {next} refused: {e.Message}");
            lastError = e.Message;
            SqlConnection.ClearAllPools();
        }
        await Task.Delay(1000);
    }
}

async Task Read()
{
    await using SqlConnection db = Connect("orders");
    await db.OpenAsync();
    // runs of consecutive numbers: where a run ends, orders are missing
    await using SqlCommand command = new("""
        WITH r AS (SELECT Number, CreatedAt, Number - ROW_NUMBER() OVER (ORDER BY Number) AS Run FROM dbo.Orders)
        SELECT MIN(Number), MAX(Number), FORMAT(MIN(CreatedAt), 'HH:mm:ss'), FORMAT(MAX(CreatedAt), 'HH:mm:ss')
        FROM r GROUP BY Run ORDER BY MIN(Number)
        """, db);
    await using SqlDataReader rows = await command.ExecuteReaderAsync();
    while (await rows.ReadAsync())
        Console.WriteLine($"in the database: orders {rows.GetInt32(0)}-{rows.GetInt32(1)}, written {rows.GetString(2)}-{rows.GetString(3)}");
}
