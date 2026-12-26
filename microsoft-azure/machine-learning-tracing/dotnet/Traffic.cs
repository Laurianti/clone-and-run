using OpenTelemetry;

static class Traffic
{
    // a setosa, a versicolor and a virginica
    static readonly double[][] flowers = [[5.1, 3.5, 1.4, 0.2], [6.0, 2.9, 4.5, 1.5], [6.9, 3.1, 5.4, 2.1]];

    // one request a second for a minute; the result is the species, or the error code
    public static async Task<Dictionary<string, int>> SendAsync(string api, bool broken)
    {
        using IDisposable quiet = SuppressInstrumentationScope.Begin(); // the clients are not part of the API: no telemetry
        using HttpClient http = new();
        Dictionary<string, int> count = [];
        DateTime end = DateTime.UtcNow.AddMinutes(1);
        for (int i = 0; DateTime.UtcNow < end; i++)
        {
            double[] f = flowers[i % flowers.Length];
            Dictionary<string, double> flower = new()
            {
                ["sepal_length"] = f[0],
                ["sepal_width"] = f[1],
                ["petal_length"] = f[2],
                ["petal_width"] = f[3],
            };
            // a broken client forgets one of the four measures
            if (broken)
            {
                flower.Remove("petal_width");
            }

            using HttpResponseMessage response = await http.PostAsJsonAsync(api, flower);
            string result = response.IsSuccessStatusCode
                ? (await response.Content.ReadFromJsonAsync<Dictionary<string, string>>())!["species"]
                : ((int)response.StatusCode).ToString();
            count[result] = count.GetValueOrDefault(result) + 1;
            await Task.Delay(1000);
        }

        return count;
    }
}
