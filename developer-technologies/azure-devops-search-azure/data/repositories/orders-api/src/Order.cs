namespace Orders;

public enum OrderStatus { Draft, Confirmed, Shipped, Delivered, Cancelled }

/// <summary>An order and the steps it can take. A step that is not allowed throws RuleException.</summary>
public sealed class Order(Guid id, string country)
{
    public Guid Id { get; } = id;
    public string Country { get; } = country;
    public OrderStatus Status { get; private set; } = OrderStatus.Draft;
    public string? TrackingNumber { get; private set; }

    public void Confirm()
    {
        if (Status != OrderStatus.Draft)
            throw new RuleException($"Only a draft can be confirmed: this order is {Status}.");
        Status = OrderStatus.Confirmed;
    }

    public void Ship(string trackingNumber)
    {
        if (Status != OrderStatus.Confirmed)
            throw new RuleException($"Only a confirmed order can be shipped: this order is {Status}.");
        TrackingNumber = trackingNumber.Trim();
        Status = OrderStatus.Shipped;
    }

    public void Cancel()
    {
        if (Status is OrderStatus.Shipped or OrderStatus.Delivered)
            throw new RuleException($"This order is {Status}: open a return instead.");
        Status = OrderStatus.Cancelled;
    }
}

public sealed class RuleException(string reason) : Exception(reason);
