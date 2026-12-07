using Common.Application.Pagination;
using Orders.Application.Orders.Models;
using Orders.Domain.Orders;

namespace Orders.Application.Orders.Services;

/// <summary>
/// Выполняет операции с заказами.
/// </summary>
public interface IOrderService
{
    /// <summary>
    /// Возвращает страницу заказов, отсортированных от новых к старым.
    /// </summary>
    /// <param name="request">Номер и размер страницы.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Страница заказов с общим количеством записей.</returns>
    /// <exception cref="FluentValidation.ValidationException">
    /// Параметры страницы не прошли валидацию.
    /// </exception>
    Task<PaginatedResult<OrderViewModel>> GetAllAsync(
        PaginatedRequest request,
        CancellationToken cancellationToken);

    /// <summary>
    /// Возвращает заказ по id.
    /// </summary>
    /// <param name="id">Идентификатор заказа.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>
    /// Данные заказа или <see langword="null"/>, если заказ не найден.
    /// </returns>
    Task<OrderViewModel?> GetOrderByIdAsync(
        Guid id,
        CancellationToken cancellationToken);


    /// <summary>
    /// Создаёт и сохраняет заказ.
    /// </summary>
    /// <param name="request">Данные нового заказа.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Данные созданного заказа с назначенными идентификатором и датой.</returns>
    /// <exception cref="FluentValidation.ValidationException">
    /// Данные заказа не прошли валидацию.
    /// </exception>
    Task<OrderViewModel> CreateOrderAsync(
        OrderUpsertModel request,
        Guid authorId,
        CancellationToken cancellationToken);


    /// <summary>
    /// Для Created отменяет заказ и публикует OrderCancelled.
    /// Для InDelivery публикует OrderCancellationRequested и возвращает CancellationRequested.
    /// Повторный запрос до ответа службы доставки возвращает тот же результат без публикации.
    /// </summary>
    /// <param name="id">Идентификатор заказа.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Результат операции согласно <see cref="OrderCancelResult"/>.</returns>
    Task<OrderCancelResult> CancelOrderByIdAsync(
        Guid id,
        CancellationToken cancellationToken);

    /// <summary>
    /// Устанавливает резерв, если заказ существует и ещё не отменён.
    /// </summary>
    /// <param name="orderId">Идентификатор заказа.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns><see langword="true"/>, если резерв подтверждён, <see langword="false"/>, если заказ отсутствует или отменён.</returns>
    Task<bool> TryReserveDeliveryAsync(Guid orderId, CancellationToken cancellationToken);


    /// <summary>
    /// Применяет статус из события доставки к заказу в состоянии Created или InDelivery.
    /// Для CancellationRequested принимает только Delivered или Cancelled.
    /// </summary>
    /// <param name="orderId">Идентификатор заказа.</param>
    /// <param name="targetStatus">Статус заказа, соответствующий событию доставки.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Задача обновления статуса заказа.</returns>
    Task ApplyDeliveryStatusAsync(Guid orderId, OrderStatus targetStatus, CancellationToken cancellationToken);

    /// <summary>
    /// Обновляет данные существующего заказа.
    /// </summary>
    /// <param name="id">Идентификатор заказа.</param>
    /// <param name="request">Новые данные заказа.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>
    /// Данные обновлённого заказа или <see langword="null"/>,
    /// если заказ не найден.
    /// </returns>
    /// <exception cref="FluentValidation.ValidationException">
    /// Новые данные заказа не прошли валидацию.
    /// </exception>
    Task<OrderUpdateResult> UpdateOrderAsync(
        Guid id,
        OrderUpsertModel request,
        CancellationToken cancellationToken);
}
