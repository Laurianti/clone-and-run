using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;

namespace FunctionsHttp;

public class Hello
{
    [Function("Hello")]
    public IActionResult Run(
        [HttpTrigger(AuthorizationLevel.Function, "get")] HttpRequest req)
    {
        string name = req.Query["name"].FirstOrDefault() ?? "world";
        return new OkObjectResult($"Hello, {name}!");
    }
}
