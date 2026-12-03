namespace Orders.Domain.Orders;

/// <summary>
/// Представляет заказ клиента.
/// </summary>
public class Order
{
    /// <summary>
    /// Возвращает или задает уникальный id заказа.
    /// </summary>
    public Guid OrderId { get; set; }

    /// <summary>
    /// Возвращает или задает уникальный id создателя заказа.
    /// </summary>
    public Guid AuthorId { get; set; }

    /// <summary>
    /// Возвращает или задает имя клиента.
    /// </summary>
    public required string CustomerName { get; set; }

    /// <summary>
    /// Возвращает или задает адрес электронной почты клиента.
    /// </summary>
    public required string CustomerEmail { get; set; }

    /// <summary>
    /// Возвращает или задает общую сумму заказа.
    /// </summary>
    public decimal TotalAmount { get; set; }

    /// <summary>
    /// Возвращает или задает дату и время создания заказа в UTC.
    /// </summary>
    public DateTime CreatedAt { get; set; }


    /// <summary>
    /// Возвращает или задает текущий статус заказа.
    /// </summary>
    public OrderStatus Status { get; set; } = OrderStatus.Created;

    /// <summary>
    /// Возвращает или задает значение, показывающее, получал ли сервис доставки резерв по этому заказу.
    /// </summary>
    public bool DeliveryReserved { get; set; }


    /// <summary>
    /// Отменяет заказ, если он ещё не доставлен и не отменён.
    /// </summary>
    /// <returns>Результат попытки отмены заказа.</returns>
    public CancelOutcome CancelOrder()
    {
        if (Status == OrderStatus.Delivered)
        {
            return CancelOutcome.AlreadyDelivered;
        }

        if (Status == OrderStatus.Cancelled)
        {
            return CancelOutcome.AlreadyCancelled;
        }

        Status = OrderStatus.Cancelled;
        return CancelOutcome.CancelledNow;
    }

    /// <summary>
    /// Переводит заказ из InDelivery в CancellationRequested.
    /// </summary>
    /// <returns><see langword="true"/>, если статус заказа изменился.</returns>
    public bool RequestCancellation()
    {
        if (Status != OrderStatus.InDelivery)
        {
            return false;
        }

        Status = OrderStatus.CancellationRequested;
        return true;
    }
}
