using System.Collections.Concurrent;

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: dotnet run --project dotnet -- <address of the load balancer>");
    return 1;
}

using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
// a new connection for every request, so the load balancer can spread them
http.DefaultRequestHeaders.ConnectionClose = true;

Console.WriteLine("Heavy load, 24 requests at a time, until there are 3 instances:");
await Load(24, TimeSpan.Zero, 3);

Console.WriteLine("Light load, one request every 2 seconds, until there is 1 instance:");
await Load(1, TimeSpan.FromSeconds(2), 1);
return 0;

// a line every minute: how many answers each instance gave
async Task Load(int parallel, TimeSpan pause, int instances)
{
    var answers = new ConcurrentDictionary<string, int>();
    var errors = 0;
    var done = false;

    var workers = Enumerable.Range(0, parallel).Select(async _ =>
    {
        while (!done)
        {
            try
            {
                var instance = await http.GetStringAsync(args[0]);
                answers.AddOrUpdate(instance, 1, (_, n) => n + 1);
            }
            catch (Exception)
            {
                Interlocked.Increment(ref errors);
            }
            await Task.Delay(pause);
        }
    }).ToArray();

    int before = 0;
    while (!done)
    {
        await Task.Delay(TimeSpan.FromMinutes(1));
        var minute = Interlocked.Exchange(ref answers, new ConcurrentDictionary<string, int>());
        var line = string.Join(", ", minute.OrderBy(a => a.Key).Select(a => $"{a.Key} {a.Value}"));
        Console.WriteLine($"{DateTime.Now:HH:mm} {line}, errors {Interlocked.Exchange(ref errors, 0)}");
        done = minute.Count == instances && before == instances; // two minutes in a row
        before = minute.Count;
    }

    await Task.WhenAll(workers);
}
