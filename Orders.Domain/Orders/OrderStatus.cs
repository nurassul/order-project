namespace Orders.Domain.Orders;

/// <summary>
/// Состояние заказа с учётом событий доставки.
/// </summary>
public enum OrderStatus
{
    /// <summary>
    /// Заказ создан и ожидает начала доставки.
    /// </summary>
    Created,

    /// <summary>
    /// Курьер начал доставку заказа.
    /// </summary>
    InDelivery,

    /// <summary>
    /// Заказ доставлен.
    /// </summary>
    Delivered,

    /// <summary>
    /// Заказ отменён.
    /// </summary>
    Cancelled,

    /// <summary>
    /// Отмена запрошена. Ожидается итоговый статус доставки.
    /// </summary>
    CancellationRequested,
}
