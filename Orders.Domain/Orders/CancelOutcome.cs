namespace Orders.Domain.Orders;

/// <summary>
/// Результат попытки немедленной отмены заказа.
/// </summary>
public enum CancelOutcome
{
    /// <summary>
    /// Заказ отменён при текущем вызове.
    /// </summary>
    CancelledNow,
    /// <summary>
    /// Заказ уже был отменён.
    /// </summary>
    AlreadyCancelled,
    /// <summary>
    /// Заказ уже доставлен.
    /// </summary>
    AlreadyDelivered
}
