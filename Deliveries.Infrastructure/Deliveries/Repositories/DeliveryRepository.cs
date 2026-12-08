using Deliveries.Domain.Models;
using Ardalis.Specification.EntityFrameworkCore;
using Common.Application.Pagination;
using Deliveries.Application.Deliveries.Models;
using Deliveries.Application.Deliveries.Repositories;
using Deliveries.Application.Deliveries.Specifications;
using Deliveries.Domain.Models.Enums;
using Deliveries.Infrastructure.Persistance;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Deliveries.Infrastructure.Deliveries.Repositories;

/// <summary>
/// Реализует чтение и сохранение доставок с использованием Entity Framework Core.
/// </summary>
public class DeliveryRepository : IDeliveryRepository
{
    private readonly DeliveryDbContext _dbContext;

    private IDbContextTransaction? _transaction;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="DeliveryRepository"/>.
    /// </summary>
    /// <param name="dbContext">Контекст базы данных доставок.</param>
    public DeliveryRepository(DeliveryDbContext dbContext)
    {
        _dbContext = dbContext;
    }


    /// <inheritdoc/>
    public async Task<bool> ExistByOrderIdAsync(Guid OrderId, CancellationToken token)
    {
        var exists = await _dbContext.Deliveries.AnyAsync(
            delivery => delivery.OrderId == OrderId,
            token);

        return exists;
    }


    /// <inheritdoc />
    public async Task<Delivery?> GetByIdAsync(Guid deliveryId, CancellationToken cancellationToken)
    {
        return await _dbContext.Deliveries
            .FirstOrDefaultAsync(delivery => delivery.DeliveryId == deliveryId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<Delivery?> GetByIdForUpdateAsync(Guid deliveryId,
        CancellationToken cancellationToken)
    {
        if (_transaction == null)
        {
            throw new InvalidOperationException("Для чтения с блокировкой необходимо начать транзакцию.");
        }

        return await _dbContext.Deliveries
            .FromSql($"SELECT * FROM \"Deliveries\" WHERE \"DeliveryId\" = {deliveryId} FOR UPDATE ")
            .SingleOrDefaultAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<Delivery?> GetByOrderIdForUpdateAsync(Guid orderId, CancellationToken cancellationToken)
    {
        if (_dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Для чтения с блокировкой необходимо начать транзакцию.");
        }

        return await _dbContext.Deliveries
            .FromSql($"SELECT * FROM \"Deliveries\" WHERE \"OrderId\" = {orderId} FOR UPDATE ")
            .SingleOrDefaultAsync(cancellationToken);
    }


    /// <inheritdoc />
    public async Task<PaginatedResult<DeliveryViewModel>> GetAllAsync(PaginatedRequest request,
        CancellationToken cancellationToken)
    {
        var specification = new DeliveryPageSpec(request);

        var totalCount = await _dbContext.Deliveries
            .CountAsync(cancellationToken);

        var items = await _dbContext.Deliveries
            .AsNoTracking()
            .WithSpecification(specification)
            .ToListAsync(cancellationToken);

        return new PaginatedResult<DeliveryViewModel>
        {
            Items = items,
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount,
        };
    }

    /// <inheritdoc />
    public async Task CancelForOrderAsync(Guid orderId, CancellationToken cancellationToken)
    {
        await _dbContext.Deliveries
            .Where(delivery => delivery.OrderId == orderId &&
                               (delivery.Status == DeliveryStatus.Pending ||
                                delivery.Status == DeliveryStatus.InTransit))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(delivery => delivery.Status, DeliveryStatus.Cancelled)
                    .SetProperty(delivery => delivery.FinishedAt, DateTime.UtcNow),
                cancellationToken);
    }


    /// <inheritdoc />
    public void Add(Delivery delivery)
    {
        _dbContext.Add(delivery);
    }

    /// <inheritdoc />
    public async Task RememberCancellationAsync(Guid orderId, CancellationToken cancellationToken)
    {
        await _dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"""
             INSERT INTO "CancelledDeliveryOrder" ("OrderId")
             VALUES ({orderId})
             ON CONFLICT ("OrderId") DO NOTHING
             """,
            cancellationToken);
    }

    public async Task<bool> IsCancellationRememberedAsync(Guid orderId, CancellationToken cancellationToken)
    {
        return await _dbContext.Set<CancelledDeliveryOrder>()
            .AnyAsync(entry => entry.OrderId == orderId, cancellationToken);
    }

    /// <inheritdoc />
    public Task LockOrderAsync(Guid orderId, CancellationToken cancellationToken)
    {
        if (_dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Для блокировки заказа нужна открытая транзакция.");
        }

        return _dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({orderId}::text, 0))",
            cancellationToken);
    }

    public async Task<DailyDeliveryReport> GetDailyReportAsync(DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken)
    {
        var res = await _dbContext.Deliveries
            .Where(delivery => delivery.FinishedAt >= fromUtc && delivery.FinishedAt < toUtc)
            .Select(delivery => new { delivery.Status, delivery.CreatedAt, delivery.FinishedAt })
            .ToListAsync(cancellationToken: cancellationToken);

        var delivered = 0;
        var cancelled = 0;
        var totalDeliveryTime = TimeSpan.Zero;

        foreach (var delivery in res)
        {
            if (delivery.Status == DeliveryStatus.Delivered)
            {
                delivered++;
                totalDeliveryTime += delivery.FinishedAt.Value - delivery.CreatedAt;
            }

            if (delivery.Status == DeliveryStatus.Cancelled)
            {
                cancelled++;
            }
        }

        return new DailyDeliveryReport
        {
            AverageDeliveryTime = delivered == 0 ? null : totalDeliveryTime / delivered,
            CancelledCount = cancelled,
            DeliveredCount = delivered,
        };
    }


    /// <inheritdoc />
    public async Task SaveChangesAsync(CancellationToken token)
    {
        await _dbContext.SaveChangesAsync(token);
    }

    /// <inheritdoc />
    public async Task BeginTransactionAsync(CancellationToken token)
    {
        if (_transaction != null)
        {
            throw new InvalidOperationException("Транзакция уже начата.");
        }


        _transaction = await _dbContext.Database.BeginTransactionAsync(token);
    }

    /// <inheritdoc />
    public async Task CommitTransactionAsync(CancellationToken token)
    {
        if (_transaction is null)
        {
            throw new InvalidOperationException("Транзакция не начата.");
        }

        try
        {
            await _transaction.CommitAsync(token);
        }
        finally
        {
            await _transaction.DisposeAsync();

            _transaction = null;
        }
    }

    /// <inheritdoc />
    public async Task RollbackTransactionAsync(CancellationToken token)
    {
        if (_transaction is null)
        {
            return;
        }

        try
        {
            await _transaction.RollbackAsync(token);
        }
        finally
        {
            await _transaction.DisposeAsync();

            _transaction = null;
        }
    }
}
