using Orders.Domain.Orders;

namespace Orders.Application.Orders.Models;

/// <summary>
/// Представляет данные заказа, возвращаемые приложением.
/// </summary>
public class OrderViewModel
{
    /// <summary>
    /// Возвращает или инициализирует уникальный id заказа.
    /// </summary>
    public Guid OrderId { get; init; }

    /// <summary>
    /// Возвращает или задает уникальный id создателя заказа.
    /// </summary>
    public Guid AuthorId { get; init; }

    /// <summary>
    /// Возвращает или инициализирует имя клиента.
    /// </summary>
    public required string CustomerName { get; init; }

    /// <summary>
    /// Возвращает или инициализирует адрес электронной почты клиента.
    /// </summary>
    public required string CustomerEmail { get; init; }

    /// <summary>
    /// Возвращает или инициализирует общую сумму заказа.
    /// </summary>
    public decimal TotalAmount { get; init; }

    /// <summary>
    /// Возвращает или инициализирует дату и время создания заказа в UTC.
    /// </summary>
    public DateTime CreatedAt { get; init; }

    /// <summary>
    /// Возвращает или инициализирует текущий статус заказа.
    /// </summary>
    public OrderStatus Status { get; init; }
}
