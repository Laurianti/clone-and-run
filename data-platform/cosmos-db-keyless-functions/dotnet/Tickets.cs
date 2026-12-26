using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using FromBodyAttribute = Microsoft.Azure.Functions.Worker.Http.FromBodyAttribute;

namespace CosmosDbKeylessFunctions;

// A document of the container: id is required, category is the partition key.
public record Ticket(string id, string category, string title, DateTime createdAt);

public record NewTicket(string category, string title);

public class Tickets
{
    // Writes a ticket. The function returns it in Document and the output binding saves it in Cosmos DB.
    [Function("CreateTicket")]
    public CreateResult Create(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "tickets")] HttpRequest request,
        [FromBody] NewTicket input)
    {
        var ticket = new Ticket(Guid.NewGuid().ToString(), input.category, input.title, DateTime.UtcNow);
        return new CreateResult { Document = ticket, Response = new CreatedResult($"/api/tickets/{ticket.category}", ticket) };
    }

    // Reads the tickets of a category. The input binding runs the query inside that partition.
    [Function("ListTickets")]
    public IActionResult List(
        [HttpTrigger(AuthorizationLevel.Function, "get", Route = "tickets/{category}")] HttpRequest request,
        [CosmosDBInput("helpdesk", "tickets", Connection = "CosmosDb",
            SqlQuery = "SELECT * FROM c WHERE c.category = {category} ORDER BY c.createdAt DESC",
            PartitionKey = "{category}")] IEnumerable<Ticket> tickets)
        => new OkObjectResult(tickets);
}

public class CreateResult
{
    [CosmosDBOutput("helpdesk", "tickets", Connection = "CosmosDb")]
    public Ticket? Document { get; set; }

    [HttpResult]
    public IActionResult? Response { get; set; }
}
