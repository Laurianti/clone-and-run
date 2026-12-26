var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

// the region is set as an environment variable of each container app
var region = Environment.GetEnvironmentVariable("REGION") ?? "local";

app.MapGet("/", () => new { region, instance = Environment.MachineName, time = DateTime.UtcNow });
app.MapGet("/health", () => "ok");

app.Run();
