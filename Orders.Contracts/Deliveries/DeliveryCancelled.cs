namespace Orders.Contracts.Deliveries;

/// <summary>
/// Сообщает об отмене доставки заказа.
/// </summary>
public class DeliveryCancelled
{
    /// <summary>
    /// Возвращает или инициализирует идентификатор заказа, к которому относится событие.
    /// </summary>
    public Guid OrderId { get; init; }
}
