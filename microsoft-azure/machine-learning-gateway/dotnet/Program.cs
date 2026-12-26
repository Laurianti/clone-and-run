using System.Net.Http.Json;

if (args.Length != 2)
{
    Console.Error.WriteLine("Usage: dotnet run --project dotnet -- <gateway-uri> <gateway-key>");
    return 1;
}

string gatewayUri = args[0];
string key = args[1];

using HttpClient http = new();
http.DefaultRequestHeaders.Add("Ocp-Apim-Subscription-Key", key);

foreach (bool broken in new[] { false, true })
{
    // a broken client sends three measures instead of four
    string[] columns = broken
        ? ["sepal_length", "sepal_width", "petal_length"]
        : ["sepal_length", "sepal_width", "petal_length", "petal_width"];
    double[] flower = broken ? [6.0, 2.9, 4.5] : [6.0, 2.9, 4.5, 1.5];

    var body = new { input_data = new { columns, index = new[] { 0 }, data = new[] { flower } } };

    Dictionary<int, int> count = [];
    Dictionary<int, string> lastBody = [];
    for (int i = 0; i < 15; i++)
    {
        using HttpResponseMessage response = await http.PostAsJsonAsync(gatewayUri, body);
        int code = (int)response.StatusCode;
        count[code] = count.GetValueOrDefault(code) + 1;
        lastBody[code] = await response.Content.ReadAsStringAsync();
    }

    Console.WriteLine(broken ? "Broken client" : "Correct client");
    foreach (int code in count.Keys.Order())
    {
        Console.WriteLine($"  {code}: {count[code]} responses, last: {lastBody[code]}");
    }

    if (!broken)
    {
        Console.WriteLine("Waiting until the gateway accepts 10 calls again");
        await Task.Delay(TimeSpan.FromSeconds(65)); // a call counts for the 60 seconds after it
    }
}

return 0;
