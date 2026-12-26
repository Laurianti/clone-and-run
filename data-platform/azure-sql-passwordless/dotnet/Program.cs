using System.Diagnostics;
using Microsoft.Data.SqlClient;

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: dotnet run --project dotnet -- <server>");
    return 1;
}

// no password: the driver looks for a Microsoft Entra sign-in on the machine
string connectionString = $"Server=tcp:{args[0]},1433;Initial Catalog=shop;Encrypt=True;Connect Timeout=60;Authentication=Active Directory Default";

Stopwatch time = Stopwatch.StartNew();

await using SqlConnection db = new(connectionString);
await db.OpenAsync();

Console.WriteLine($"Connected in {time.ElapsedMilliseconds} ms to {db.Database}.\n");

await Run(db, """
    IF OBJECT_ID('dbo.Items') IS NULL
        CREATE TABLE dbo.Items (
            Id INT IDENTITY PRIMARY KEY,
            Name NVARCHAR(60) NOT NULL,
            Price DECIMAL(8,2) NOT NULL);
    """);

await Run(db, "TRUNCATE TABLE dbo.Items;");

foreach ((string name, decimal price) in new[]
{
    ("Keyboard", 49.90m),
    ("Monitor", 199.00m),
    ("Network cable", 7.50m),
})
{
    await using SqlCommand insert = db.CreateCommand();
    insert.CommandText = "INSERT INTO dbo.Items (Name, Price) VALUES (@name, @price);";
    insert.Parameters.AddWithValue("@name", name);
    insert.Parameters.AddWithValue("@price", price);
    await insert.ExecuteNonQueryAsync();
}

await using SqlCommand select = db.CreateCommand();
select.CommandText = "SELECT Id, Name, Price FROM dbo.Items ORDER BY Price DESC;";

await using SqlDataReader rows = await select.ExecuteReaderAsync();
while (await rows.ReadAsync())
{
    Console.WriteLine($"{rows.GetInt32(0)}  {rows.GetString(1),-14} {rows.GetDecimal(2),8:N2} EUR");
}

Console.WriteLine($"\nAll of it in {time.ElapsedMilliseconds} ms.");
return 0;

static async Task Run(SqlConnection db, string sql)
{
    await using SqlCommand command = db.CreateCommand();
    command.CommandText = sql;
    await command.ExecuteNonQueryAsync();
}
