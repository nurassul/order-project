namespace Deliveries.Application.Deliveries.Models;

/// <summary>
///
/// </summary>
public class DailyDeliveryReport
{
    /// <summary>
    ///
    /// </summary>
    public int DeliveredCount { get; init; }


    /// <summary>
    ///
    /// </summary>
    public int CancelledCount { get; init; }

    /// <summary>
    ///
    /// </summary>
    public TimeSpan? AverageDeliveryTime { get; init; }
}
