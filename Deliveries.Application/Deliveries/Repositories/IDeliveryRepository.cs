using Deliveries.Domain.Models;
using Common.Application.Pagination;
using Deliveries.Application.Deliveries.Models;

namespace Deliveries.Application.Deliveries.Repositories;

/// <summary>
/// Предоставляет операции чтения и сохранения доставок.
/// </summary>
public interface IDeliveryRepository
{
    /// <summary>
    /// Проверяет наличие доставки для указанного заказа.
    /// </summary>
    /// <param name="OrderId">Идентификатор заказа.</param>
    /// <param name="token">Токен отмены операции.</param>
    /// <returns>Задача, результат которой равен true, если доставка для заказа существует; иначе false.</returns>
    Task<bool> ExistByOrderIdAsync(
        Guid OrderId,
        CancellationToken token);

    /// <summary>
    /// Возвращает доставку по её идентификатору.
    /// </summary>
    /// <param name="deliveryId">Идентификатор доставки.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Задача, результатом которой является доставка или null, если она не найдена.</returns>
    Task<Delivery?> GetByIdAsync(Guid deliveryId, CancellationToken cancellationToken);

    /// <summary>
    ///
    /// </summary>
    /// <param name="deliveryId"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<Delivery?> GetByIdForUpdateAsync(Guid deliveryId, CancellationToken cancellationToken);


    /// <summary>
    /// Возвращает список доставок.
    /// </summary>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Задача, результатом которой является список доставок.</returns>
    Task<PaginatedResult<DeliveryViewModel>> GetAllAsync(PaginatedRequest request, CancellationToken cancellationToken);


    /// <summary>
    ///
    /// </summary>
    /// <param name="orderId"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task CancelForOrderAsync(Guid orderId, CancellationToken cancellationToken);

    /// <summary>
    /// Добавляет доставку в контекст без сохранения в базе данных.
    /// </summary>
    /// <param name="delivery">Добавляемая доставка.</param>
    void Add(Delivery delivery);

    /// <summary>
    /// Сохраняет накопленные изменения в базе данных.
    /// </summary>
    /// <param name="token">Токен отмены операции.</param>
    /// <returns>Задача, представляющая сохранение изменений.</returns>
    Task SaveChangesAsync(CancellationToken token);


    /// <summary>
    /// Начать транзакцию
    /// </summary>
    /// <param name="token"></param>
    /// <returns></returns>
    Task BeginTransactionAsync(CancellationToken token);


    /// <summary>
    /// Закоммитеть транзакцию
    /// </summary>
    /// <param name="token"></param>
    /// <returns></returns>
    Task CommitTransactionAsync(CancellationToken token);


    /// <summary>
    /// Откат транзакции
    /// </summary>
    /// <param name="token"></param>
    /// <returns></returns>
    Task RollbackTransactionAsync(CancellationToken token);







}
