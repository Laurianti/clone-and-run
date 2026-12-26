using Azure.Monitor.Query.Logs;
using Azure.Monitor.Query.Logs.Models;

// the same numbers as the Application Insights pages in the portal
class Report(LogsQueryClient logs, string workspaceId, DateTimeOffset start)
{
    // the data takes a few minutes to arrive
    public async Task WaitAsync(int requests, int predictions)
    {
        string query = $"""
            print Ready = toscalar(AppRequests | count) >= {requests}
                and toscalar(AppDependencies | count) >= {requests}
                and toscalar(AppMetrics | where Name == "iris.predictions" | summarize sum(Sum)) >= {predictions}
            """;
        DateTimeOffset limit = DateTimeOffset.UtcNow.AddMinutes(10);
        while ((await QueryAsync(query))[0].GetBoolean("Ready") != true && DateTimeOffset.UtcNow < limit)
        {
            await Task.Delay(TimeSpan.FromSeconds(15));
        }
    }

    public async Task PrintAsync()
    {
        foreach (LogsTableRow row in await QueryAsync("""
            union (AppRequests | extend Call = "requests to iris-api"), (AppDependencies | extend Call = "calls to the model")
            | summarize Count = count(), Milliseconds = avg(DurationMs) by Call, ResultCode
            | order by Call desc, ResultCode asc
            """))
        {
            Console.WriteLine($"  {row["Count"]} {row["Call"]} with code {row["ResultCode"]}, {row.GetDouble("Milliseconds"):0} ms on average");
        }

        foreach (LogsTableRow row in await QueryAsync("""
            AppRequests | where Success | top 1 by TimeGenerated
            | join kind=inner AppDependencies on OperationId
            | project Species = tostring(Properties["iris.species"]), Request = DurationMs, Model = DurationMs1
            """))
        {
            Console.WriteLine($"  one request end to end: {row.GetDouble("Request"):0.0} ms, of which {row.GetDouble("Model"):0.0} in the model, species {row["Species"]}");
        }

        foreach (LogsTableRow row in await QueryAsync("""
            AppMetrics | where Name == "iris.predictions"
            | summarize Count = sum(Sum) by Species = tostring(Properties.species) | order by Species asc
            """))
        {
            Console.WriteLine($"  {row["Count"]} predictions of {row["Species"]}");
        }
    }

    async Task<IReadOnlyList<LogsTableRow>> QueryAsync(string query) =>
        (await logs.QueryWorkspaceAsync(workspaceId, query, new LogsQueryTimeRange(start, DateTimeOffset.UtcNow))).Value.Table.Rows;
}
