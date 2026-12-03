using Common.Application.Pagination;
using Orders.Application.Orders.Models;
using Orders.Domain.Orders;

namespace Orders.Application.Orders.Repositories;


/// <summary>
/// Предоставляет операции чтения и сохранения заказов.
/// </summary>
public interface IOrderRepository
{


    /// <summary>
    /// Возвращает страницу заказов, отсортированных от новых к старым.
    /// </summary>
    /// <param name="request">Проверенные параметры страницы.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>
    /// Страница данных заказов с общим количеством записей.
    /// </returns>
    Task<PaginatedResult<OrderViewModel>> GetAllAsync(
        PaginatedRequest request,
        CancellationToken cancellationToken);


    /// <summary>
    /// Возвращает заказ по id.
    /// Изменения полученного заказа можно сохранить вызовом
    /// <see cref="SaveChangesAsync"/>.
    /// </summary>
    /// <param name="id">Идентификатор заказа.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>
    /// Заказ или <see langword="null"/>, если он не найден.
    /// </returns>
    Task<Order?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken);

    /// <summary>
    /// Читает запись и блокирует её до завершения текущей транзакции.
    /// </summary>
    /// <param name="orderId">Идентификатор заказа.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Запись или <see langword="null"/>, если она отсутствует.</returns>
    Task<Order?> GetByIdForUpdateAsync(Guid orderId, CancellationToken cancellationToken);


    /// <summary>
    /// Устанавливает и сохраняет признак резервирования для существующего заказа.
    /// </summary>
    /// <param name="orderId">Идентификатор заказа.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns><see langword="true"/> при первом и повторном резервировании, <see langword="false"/> при отсутствии или отмене заказа.</returns>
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
    /// Регистрирует заказ для добавления при следующем сохранении изменений.
    /// </summary>
    /// <param name="order">Добавляемый заказ.</param>
    void Add(Order order);

    /// <summary>
    /// Регистрирует заказ для удаления при следующем сохранении изменений.
    /// </summary>
    /// <param name="order">Удаляемый заказ.</param>
    void Remove(Order order);

    /// <summary>
    /// Сохраняет накопленные изменения в хранилище.
    /// </summary>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Задача, представляющая операцию сохранения.</returns>
    Task SaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Открывает транзакцию.
    /// </summary>
    /// <param name="token">Токен отмены операции.</param>
    /// <returns>Задача открытия транзакции.</returns>
    Task BeginTransactionAsync(CancellationToken token);


    /// <summary>
    /// Фиксирует текущую транзакцию.
    /// </summary>
    /// <param name="token">Токен отмены операции.</param>
    /// <returns>Задача фиксации изменений.</returns>
    Task CommitTransactionAsync(CancellationToken token);


    /// <summary>
    /// Откатывает текущую транзакцию.
    /// </summary>
    /// <param name="token">Токен отмены операции.</param>
    /// <returns>Задача отката изменений.</returns>
    Task RollbackTransactionAsync(CancellationToken token);







}
