namespace Orders.Contracts.Deliveries;

/// <summary>
/// Сообщает о начале доставки заказа.
/// </summary>
public class DeliveryStarted
{
    /// <summary>
    /// Возвращает или инициализирует идентификатор заказа, к которому относится событие.
    /// </summary>
    public Guid OrderId { get; init; }
}
