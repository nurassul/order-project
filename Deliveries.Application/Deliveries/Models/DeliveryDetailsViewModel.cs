namespace Deliveries.Application.Deliveries.Models;

/// <summary>
/// Карточка доставки с данными связанного заказа из Orders.
/// </summary>
public class DeliveryDetailsViewModel : DeliveryViewModel
{
    /// <summary>
    /// Сумма заказа в строковом представлении с инвариантной культурой.
    /// </summary>
    public required string OrderTotalAmount { get; init; }

    /// <summary>
    /// Название текущего статуса заказа в Orders.
    /// </summary>
    public required string OrderStatus { get; init; }
}
