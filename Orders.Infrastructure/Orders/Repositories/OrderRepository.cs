using Ardalis.Specification.EntityFrameworkCore;
using Common.Application.Pagination;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Orders.Application.Orders.Models;
using Orders.Application.Orders.Repositories;
using Orders.Application.Orders.Specifications;
using Orders.Domain.Orders;
using Orders.Infrastructure.Persistence;

namespace Orders.Infrastructure.Orders.Repositories;

/// <summary>
/// Реализует чтение и сохранение заказов с использованием Entity Framework Core.
/// </summary>
public class OrderRepository : IOrderRepository
{
    private readonly OrderDbContext _dbContext;

    private IDbContextTransaction? _transaction;


    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="OrderRepository"/>.
    /// </summary>
    /// <param name="dbContext">Контекст базы данных заказов.</param>
    public OrderRepository(OrderDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    /// <inheritdoc />
    public async Task<PaginatedResult<OrderViewModel>> GetAllAsync(
        PaginatedRequest request,
        CancellationToken cancellationToken)
    {
        var specification = new OrdersPageSpec(request);

        var totalCount = await _dbContext.Orders
            .CountAsync(cancellationToken);

        var items = await _dbContext.Orders
            .AsNoTracking()
            .WithSpecification(specification)
            .ToListAsync(cancellationToken);

        return new PaginatedResult<OrderViewModel>
        {
            Items = items,
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount,
        };
    }


    /// <inheritdoc />
    public Task<Order?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        return _dbContext.Orders
            .FirstOrDefaultAsync(
                order => order.OrderId == id,
                cancellationToken);
    }

    /// <inheritdoc />
    public async Task<Order?> GetByIdForUpdateAsync(Guid orderId, CancellationToken cancellationToken)
    {
        if (_transaction == null)
        {
            throw new InvalidOperationException("Для чтения с блокировкой необходимо начать транзакцию.");
        }

        return await _dbContext.Orders
            .FromSql($"SELECT * FROM \"Orders\" WHERE \"OrderId\" = {orderId} FOR UPDATE ")
            .SingleOrDefaultAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> TryReserveDeliveryAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var affectedRows = await _dbContext.Orders
            .Where(order => order.OrderId == orderId && order.Status != OrderStatus.Cancelled)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(order => order.DeliveryReserved, true),
                cancellationToken);

        return affectedRows == 1;
    }


    /// <inheritdoc />
    public async Task ApplyDeliveryStatusAsync(
        Guid orderId,
        OrderStatus targetStatus,
        CancellationToken cancellationToken)
    {
        await _dbContext.Orders
            .Where(order => order.OrderId == orderId
                            && order.Status != targetStatus
                            && ((order.Status == OrderStatus.Created || order.Status == OrderStatus.InDelivery)
                                || (order.Status == OrderStatus.CancellationRequested &&
                                    (targetStatus == OrderStatus.Cancelled || targetStatus == OrderStatus.Delivered))
                            ))
            .ExecuteUpdateAsync(
                setters =>
                    setters.SetProperty(order => order.Status, targetStatus),
                cancellationToken);
    }

    /// <inheritdoc />
    public void Add(Order order)
    {
        _dbContext.Orders.Add(order);
    }

    /// <inheritdoc />
    public void Remove(Order order)
    {
        _dbContext.Orders.Remove(order);
    }

    /// <inheritdoc />
    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        await _dbContext.SaveChangesAsync(cancellationToken);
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
