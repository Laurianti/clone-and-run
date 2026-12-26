using Azure.Identity;
using Azure.Monitor.Query.Logs;

switch (args)
{
    case ["probe", var address]:
        await Probe(address);
        return 0;
    case ["rules", var workspace]:
        await Rules(workspace);
        return 0;
    default:
        Console.Error.WriteLine("Usage: dotnet run --project dotnet/WafProbe -- probe <address> | rules <workspace ID>");
        return 1;
}

async Task Probe(string address)
{
    (string Name, string Customer)[] tests =
    [
        ("normal", "alice"),
        ("normal, with an apostrophe", "O'Brien"),
        ("SQL injection", "' OR 1=1 --"),
        ("SQL injection, UNION", "1 UNION SELECT password FROM users"),
        ("script", "<script>alert(1)</script>"),
        ("path traversal", "../../../../etc/passwd"),
        ("command injection", "; cat /etc/passwd"),
    ];
    using var http = new HttpClient();
    foreach (var (name, customer) in tests)
    {
        var response = await http.GetAsync($"{address}/orders?customer={Uri.EscapeDataString(customer)}");
        string body = await response.Content.ReadAsStringAsync();
        string answer = body.Contains("Application-Gateway") ? "stopped by the Application Gateway" : body;
        Console.WriteLine($"{(int)response.StatusCode}  {name,-28} {answer}");
    }
}

async Task Rules(string workspace)
{
    var logs = new LogsQueryClient(new DefaultAzureCredential());
    const string query = """
        AGWFirewallLogs
        | summarize Actions = tostring(make_set(Action)) by RequestUri, RuleId, Message
        | order by RequestUri asc, RuleId asc
        """;

    Console.WriteLine("Waiting for the logs, which take a few minutes to arrive");
    while (true)
    {
        var result = await logs.QueryWorkspaceAsync(workspace, query, new LogsQueryTimeRange(TimeSpan.FromHours(1)));
        var rows = result.Value.Table.Rows;
        if (rows.Count(r => r.GetString("Actions").Contains("Blocked")) >= 5) // the five attacks
        {
            foreach (var request in rows.GroupBy(r => r.GetString("RequestUri")))
            {
                Console.WriteLine(Uri.UnescapeDataString(request.Key));
                foreach (var rule in request)
                    Console.WriteLine($"  {rule.GetString("RuleId")} {rule.GetString("Message")}");
            }
            return;
        }
        await Task.Delay(TimeSpan.FromSeconds(15));
    }
}
