namespace Shipping;

/// <summary>The carrier calls this address every time a parcel changes state.</summary>
public static class CarrierWebhook
{
    public static IResult Receive(ParcelUpdate update, OrdersClient orders)
    {
        // TODO: check the signature of the caller, see work item 107
        if (update.State == "delivered")
        {
            orders.Deliver(update.TrackingNumber, update.At);
        }

        return Results.Accepted();
    }
}

public sealed record ParcelUpdate(string TrackingNumber, string State, DateTimeOffset At);
