namespace Shipping;

/// <summary>Decides in how many boxes an order travels and on which day it leaves.</summary>
public static class ParcelPlanner
{
    private const decimal HeaviestBoxKg = 30m; // the carriers refuse more

    public static int Boxes(decimal orderKg) => (int)Math.Ceiling(orderKg / HeaviestBoxKg);

    /// <summary>
    /// Parcels leave from Monday to Wednesday, so that no plant spends the weekend in a depot.
    /// When the night on the way is colder than 3 degrees, the parcel waits.
    /// </summary>
    public static DateOnly Departure(DateOnly earliest, Func<DateOnly, double> coldestNight)
    {
        DateOnly day = earliest;
        while (day.DayOfWeek is not (DayOfWeek.Monday or DayOfWeek.Tuesday or DayOfWeek.Wednesday) || coldestNight(day) < 3)
        {
            day = day.AddDays(1);
        }

        return day;
    }
}
