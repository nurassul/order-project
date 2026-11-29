namespace Orders.Contracts.Deliveries;

/// <summary>
/// Сообщает о вручении заказа.
/// </summary>
public class DeliveryCompleted
{
    /// <summary>
    /// Возвращает или инициализирует идентификатор заказа, к которому относится событие.
    /// </summary>
    public Guid OrderId { get; init; }
}
