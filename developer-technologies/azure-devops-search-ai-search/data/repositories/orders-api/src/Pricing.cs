namespace Orders;

/// <summary>What the customer pays: the plants, less the discount, plus the delivery.</summary>
public static class Pricing
{
    public static decimal Discount(decimal subtotal) => subtotal switch
    {
        >= 200m => subtotal * 0.10m,
        >= 80m => subtotal * 0.05m,
        _ => 0m,
    };

    /// <summary>In Ireland the delivery is free from 50 euro, counted after the discount.</summary>
    public static decimal DeliveryFee(decimal subtotal, string country)
    {
        if (country != "IE") return 14.90m;
        return subtotal - Discount(subtotal) >= 50m ? 0m : 4.90m;
    }
}
