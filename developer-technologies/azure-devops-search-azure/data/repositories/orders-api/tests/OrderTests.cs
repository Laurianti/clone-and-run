namespace Orders.Tests;

public class OrderTests
{
    [Fact]
    public void A_shipped_order_is_not_cancelled()
    {
        Order order = new(Guid.NewGuid(), "IE");
        order.Confirm();
        order.Ship("TRK-1");

        Assert.Throws<RuleException>(order.Cancel);
        Assert.Equal(OrderStatus.Shipped, order.Status);
    }

    [Fact]
    public void The_tracking_number_has_no_spaces_around_it()
    {
        Order order = new(Guid.NewGuid(), "IE");
        order.Confirm();
        order.Ship("  TRK-1 ");

        Assert.Equal("TRK-1", order.TrackingNumber);
    }
}
