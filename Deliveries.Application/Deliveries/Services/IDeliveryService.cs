using Common.Application.Pagination;
using Deliveries.Application.Deliveries.Models;

namespace Deliveries.Application.Deliveries.Services;

/// <summary>
/// Предоставляет сценарии создания, чтения и изменения статусов доставок.
/// </summary>
public interface IDeliveryService
{
    /// <summary>
    /// Создаёт доставку для заказа, если она ещё не существует.
    /// </summary>
    /// <param name="orderId">Идентификатор заказа.</param>
    /// <param name="customerName">Имя клиента.</param>
    /// <param name="customerEmail">Адрес электронной почты клиента.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Задача, результатом которой является идентификатор созданной доставки или null, если доставка уже существует.</returns>
    Task<Guid?> CreateForOrderAsync(
        Guid orderId,
        string customerName,
        string customerEmail,
        CancellationToken cancellationToken);

    /// <summary>
    /// Возвращает страницу моделей доставки.
    /// </summary>
    /// <param name="request">Параметры пагинации.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Задача, результатом которой является страница моделей доставки.</returns>
    Task<PaginatedResult<DeliveryViewModel>> GetAllAsync(PaginatedRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Возвращает модель доставки по её идентификатору.
    /// </summary>
    /// <param name="id">Идентификатор доставки.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Задача, результатом которой является модель доставки или null, если она не найдена.</returns>
    Task<DeliveryViewModel?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Отменяет доставку заказа в статусе Pending или InTransit.
    /// </summary>
    /// <param name="orderId">Идентификатор заказа.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Задача отмены незавершённой доставки.</returns>
    Task CancelForOrderAsync(Guid orderId, CancellationToken cancellationToken);

    /// <summary>
    /// Начинает доставку, изменяя статус на InTransit.
    /// </summary>
    /// <param name="id">Идентификатор доставки.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Задача с обновлённой моделью доставки или null, если доставка не найдена.</returns>
    /// <exception cref="global::Deliveries.Domain.Exceptions.InvalidDeliveryStatusException">Переход из текущего статуса запрещён.</exception>
    Task<DeliveryViewModel?> StartDelivery(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Подтверждает доставку, изменяя статус на Delivered.
    /// </summary>
    /// <param name="id">Идентификатор доставки.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Задача с обновлённой моделью доставки или null, если доставка не найдена.</returns>
    /// <exception cref="global::Deliveries.Domain.Exceptions.InvalidDeliveryStatusException">Переход из текущего статуса запрещён.</exception>
    Task<DeliveryViewModel?> ConfirmDelivery(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Отменяет доставку, изменяя статус на Cancelled.
    /// </summary>
    /// <param name="id">Идентификатор доставки.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Задача с обновлённой моделью доставки или null, если доставка не найдена.</returns>
    /// <exception cref="global::Deliveries.Domain.Exceptions.InvalidDeliveryStatusException">Переход из текущего статуса запрещён.</exception>
    Task<DeliveryViewModel?> CancelDelivery(Guid id, CancellationToken cancellationToken);


    /// <summary>
    /// Отменяет незавершённую доставку и публикует итоговый статус найденной доставки.
    /// </summary>
    /// <param name="orderId">Идентификатор заказа.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Задача обработки запроса на отмену.</returns>
    Task HandleCancellationRequestAsync(Guid orderId, CancellationToken cancellationToken);
}
