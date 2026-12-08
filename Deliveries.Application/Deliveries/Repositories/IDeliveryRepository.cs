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
    /// Читает запись и блокирует её до завершения текущей транзакции.
    /// </summary>
    /// <param name="deliveryId">Идентификатор доставки.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Запись или <see langword="null"/>, если она отсутствует.</returns>
    Task<Delivery?> GetByIdForUpdateAsync(Guid deliveryId, CancellationToken cancellationToken);


    /// <summary>
    /// Находит доставку по идентификатору заказа и блокирует строку до завершения текущей транзакции.
    /// </summary>
    /// <param name="orderId">Идентификатор заказа.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Доставка или <see langword="null"/>, если она не найдена.</returns>
    Task<Delivery?> GetByOrderIdForUpdateAsync(Guid orderId, CancellationToken cancellationToken);


    /// <summary>
    /// Возвращает страницу доставок.
    /// </summary>
    /// <param name="request">Номер и размер страницы.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Задача, результатом которой является список доставок.</returns>
    Task<PaginatedResult<DeliveryViewModel>> GetAllAsync(PaginatedRequest request, CancellationToken cancellationToken);


    /// <summary>
    /// Отменяет доставку заказа в статусе Pending или InTransit.
    /// </summary>
    /// <param name="orderId">Идентификатор заказа.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Задача отмены незавершённой доставки.</returns>
    Task CancelForOrderAsync(Guid orderId, CancellationToken cancellationToken);

    /// <summary>
    /// Добавляет доставку в контекст без сохранения в базе данных.
    /// </summary>
    /// <param name="delivery">Добавляемая доставка.</param>
    void Add(Delivery delivery);

    /// <summary>
    /// Запоминает отмену заказа на случай позднего получения события создания.
    /// </summary>
    /// <param name="orderId">Идентификатор заказа.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Задача сохранения отметки об отмене.</returns>
    Task RememberCancellationAsync(Guid orderId, CancellationToken cancellationToken);

    /// <summary>
    /// Проверяет, была ли ранее получена отмена заказа.
    /// </summary>
    /// <param name="orderId">Идентификатор заказа.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Признак ранее полученной отмены.</returns>
    Task<bool> IsCancellationRememberedAsync(Guid orderId, CancellationToken cancellationToken);

    /// <summary>
    /// Получает транзакционную блокировку для операций с доставкой данного заказа.
    /// </summary>
    /// <param name="orderId">Идентификатор заказа.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Задача получения блокировки.</returns>
    Task LockOrderAsync(Guid orderId, CancellationToken cancellationToken);

    /// <summary>
    /// Считает вручения, отмены и среднее время до вручения за заданный интервал UTC.
    /// </summary>
    /// <param name="fromUtc">Начало интервала UTC включительно.</param>
    /// <param name="toUtc">Конец интервала UTC исключительно.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Сводка за интервал. При отсутствии вручений средняя длительность равна null.</returns>
    Task<DailyDeliveryReport> GetDailyReportAsync(DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Сохраняет накопленные изменения в базе данных.
    /// </summary>
    /// <param name="token">Токен отмены операции.</param>
    /// <returns>Задача, представляющая сохранение изменений.</returns>
    Task SaveChangesAsync(CancellationToken token);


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
