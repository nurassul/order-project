namespace Orders.Contracts.Orders;

/// <summary>
/// Сообщает о создании заказа.
/// </summary>
public class OrderCreated
{
    /// <summary>
    /// Возвращает или инициализирует уникальный id заказа.
    /// </summary>
    public Guid OrderId { get; init; }

    /// <summary>
    /// Возвращает или инициализирует имя клиента.
    /// </summary>
    public required string CustomerName { get; init; }

    /// <summary>
    /// Возвращает или инициализирует почту клиента.
    /// </summary>
    public required string CustomerEmail { get; init; }

    /// <summary>
    /// Возвращает или инициализирует общую сумму заказа.
    /// </summary>
    public decimal TotalAmount { get; init; }

    /// <summary>
    /// Возвращает или инициализирует время создания заказа.
    /// </summary>
    public DateTime CreatedAt { get; init; }
}
