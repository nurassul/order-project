namespace Orders.Contracts.Orders;

/// <summary>
/// Запрос на отмену доставки заказа.
/// </summary>
public class OrderCancellationRequested
{
    /// <summary>
    /// Возвращает или задает идентификатор заказа, доставку которого требуется отменить.
    /// </summary>
    public Guid OrderId { get; set; }
}
