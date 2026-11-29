namespace Orders.Contracts.Orders;

/// <summary>
/// Сообщает об отмене заказа и инициирует отмену его доставки.
/// </summary>
public class OrderCancelled
{
    /// <summary>
    /// Возвращает или инициализирует идентификатор заказа, к которому относится событие.
    /// </summary>
    public Guid OrderId { get; init; }
}
