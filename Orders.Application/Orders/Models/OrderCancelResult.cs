namespace Orders.Application.Orders.Models;

/// <summary>
/// Описывает результат отмены заказа.
/// </summary>
public enum OrderCancelResult
{
    /// <summary>
    /// Заказ отменён или уже был отменён.
    /// </summary>
    Cancelled,

    /// <summary>
    /// Заказ с указанным идентификатором отсутствует.
    /// </summary>
    NotFound,

    /// <summary>
    /// Доставленный заказ нельзя отменить.
    /// </summary>
    AlreadyDelivered,

    /// <summary>
    /// Запрос на отмену принят или уже ожидает ответа службы доставки.
    /// </summary>
    CancellationRequested
}


