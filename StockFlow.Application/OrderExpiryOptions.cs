namespace StockFlow.Application;

public sealed class OrderExpiryOptions
{
    public TimeSpan ReservationDuration { get; set; } = TimeSpan.FromMinutes(15);
    public TimeSpan SweepInterval { get; set; } = TimeSpan.FromSeconds(30);
}
