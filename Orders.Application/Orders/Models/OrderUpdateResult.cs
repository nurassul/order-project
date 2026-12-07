namespace Orders.Application.Orders.Models;

/// <summary>
/// Описывает результат обновление заказа.
/// </summary>
public record OrderUpdateResult(
    OrderUpdateOutcome Outcome,
    OrderViewModel? Order
);

/// <summary>
///
/// </summary>
public enum OrderUpdateOutcome
{
    /// <summary>
    ///
    /// </summary>
    Updated,

    /// <summary>
    ///
    /// </summary>
    NotFound,

    /// <summary>
    ///
    /// </summary>
    StatusConflict,
}
