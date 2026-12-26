using System.Net.Http.Headers;
using System.Net.Http.Json;
using Azure.Core;
using Azure.Identity;

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: dotnet run --project dotnet/SendFlowers -- <endpoint address>");
    return 1;
}

// average measures and standard deviation of the three species, in cm
double[][] means = [[5.0, 3.4, 1.5, 0.2], [5.9, 2.8, 4.3, 1.3], [6.6, 3.0, 5.6, 2.0]];
double[][] deviations = [[0.35, 0.38, 0.17, 0.11], [0.52, 0.31, 0.47, 0.20], [0.64, 0.32, 0.55, 0.27]];

AccessToken token = await new DefaultAzureCredential().GetTokenAsync(new TokenRequestContext(["https://ml.azure.com/.default"]));
using HttpClient http = new();
http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);

// first flowers like those of the training, then the same flowers with petals 50% longer and wider
foreach (double petalFactor in new[] { 1.0, 1.5 })
{
    Random random = new(42);
    double Normal(double mean, double deviation) =>
        mean + deviation * Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());

    int sent = 0;
    for (int request = 0; request < 30; request++)
    {
        double[][] flowers = new double[10][];
        for (int i = 0; i < flowers.Length; i++)
        {
            int species = random.Next(3);
            double[] flower = new double[4];
            for (int c = 0; c < 4; c++)
            {
                flower[c] = Math.Round(Math.Max(0.1, Normal(means[species][c], deviations[species][c])), 1);
            }
            flower[2] = Math.Round(flower[2] * petalFactor, 1);
            flower[3] = Math.Round(flower[3] * petalFactor, 1);
            flowers[i] = flower;
        }

        var body = new
        {
            input_data = new
            {
                columns = new[] { "sepal_length", "sepal_width", "petal_length", "petal_width" },
                index = Enumerable.Range(0, flowers.Length),
                data = flowers,
            },
        };

        using HttpResponseMessage response = await http.PostAsJsonAsync(args[0], body);
        response.EnsureSuccessStatusCode();
        sent += flowers.Length;
    }

    Console.WriteLine($"{sent} flowers sent, petal factor {petalFactor}");
}
return 0;
