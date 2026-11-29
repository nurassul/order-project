namespace Orders.Application.Orders.Models;

/// <summary>
/// Описывает результат попытки удалить заказ до резервирования доставки.
/// </summary>
public enum OrderCancelResult
{
    /// <summary>
    /// Заказ удалён.
    /// </summary>
    Cancelled,

    /// <summary>
    /// Заказ с указанным идентификатором отсутствует.
    /// </summary>
    NotFound,

    /// <summary>
    /// Сервис доставки уже зарезервировал заказ, поэтому заказ сохранён.
    /// </summary>
    AlreadyDelivered
}
