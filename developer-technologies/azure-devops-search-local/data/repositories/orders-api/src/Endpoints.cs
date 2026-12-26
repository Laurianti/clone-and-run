namespace Orders;

public static class Endpoints
{
    public static void MapOrders(this WebApplication app)
    {
        app.MapPost("/orders/{id:guid}/confirm", (Guid id, OrderStore store) => Step(store, id, order => order.Confirm()));
        app.MapPost("/orders/{id:guid}/ship", (Guid id, Label label, OrderStore store) => Step(store, id, order => order.Ship(label.TrackingNumber)));
        app.MapPost("/orders/{id:guid}/cancel", (Guid id, OrderStore store) => Step(store, id, order => order.Cancel()));
    }

    // a broken rule is an answer, not a crash: 409 with the reason
    private static IResult Step(OrderStore store, Guid id, Action<Order> step)
    {
        if (store.Find(id) is not { } order) return Results.NotFound();

        try
        {
            step(order);
        }
        catch (RuleException e)
        {
            return Results.Conflict(new { error = e.Message });
        }

        store.Save(order);
        return Results.Ok(order);
    }
}

public sealed record Label(string TrackingNumber);
