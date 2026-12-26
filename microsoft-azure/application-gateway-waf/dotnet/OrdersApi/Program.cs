var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

app.MapGet("/", () => "orders api");
// echoes what it receives: with the firewall only watching, the attacks get here
app.MapGet("/orders", (string? customer) => new { customer, time = DateTime.UtcNow });

app.Run();
