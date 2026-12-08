namespace Deliveries.Application.Deliveries.Models;

/// <summary>
///
/// </summary>
public class DeliveryDetailsViewModel : DeliveryViewModel
{
    /// <summary>
    ///
    /// </summary>
    public required string OrderTotalAmount { get; init; }

    /// <summary>
    ///
    /// </summary>
    public required string OrderStatus { get; init; }
}
