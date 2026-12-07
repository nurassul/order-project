using Common.Abstractions;
using Common.Application.Pagination;
using FluentValidation;
using Orders.Application.Orders.Models;
using Orders.Application.Orders.Repositories;
using Orders.Contracts.Orders;
using Orders.Domain.Orders;

namespace Orders.Application.Orders.Services;

/// <summary>
/// Выполняет сценарии работы с заказами с использованием репозитория.
/// </summary>
public class OrderService : IOrderService
{
    private readonly IOrderRepository _repository;
    private readonly IValidator<OrderUpsertModel> _validator;
    private readonly IValidator<PaginatedRequest> _paginationValidator;
    private readonly IEventPublisher _eventPublisher;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="OrderService"/>.
    /// </summary>
    /// <param name="repository">Репозиторий заказов.</param>
    /// <param name="validator">Валидатор данных создания и обновления заказа.</param>
    /// <param name="paginationValidator">Валидатор параметров страницы.</param>
    /// <param name="eventPublisher">Общий публикатор событий.</param>
    public OrderService(
        IOrderRepository repository,
        IValidator<OrderUpsertModel> validator,
        IValidator<PaginatedRequest> paginationValidator,
        IEventPublisher eventPublisher)
    {
        _repository = repository;
        _validator = validator;
        _paginationValidator = paginationValidator;
        _eventPublisher = eventPublisher;
    }

    /// <inheritdoc />
    public async Task<PaginatedResult<OrderViewModel>> GetAllAsync(
        PaginatedRequest request,
        CancellationToken cancellationToken)
    {
        await _paginationValidator.ValidateAndThrowAsync(
            request, cancellationToken);

        return await _repository.GetAllAsync(request, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<OrderViewModel?> GetOrderByIdAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var order = await _repository.GetByIdAsync(id, cancellationToken);

        return order is null ? null : ToViewModel(order);
    }

    /// <inheritdoc />
    public async Task<OrderViewModel> CreateOrderAsync(
        OrderUpsertModel request,
        Guid authorId,
        CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(request, cancellationToken);


        var order = new Order
        {
            OrderId = Guid.NewGuid(),
            AuthorId = authorId,
            CustomerName = request.CustomerName,
            CustomerEmail = request.CustomerEmail,
            TotalAmount = request.TotalAmount,
            CreatedAt = DateTime.UtcNow,
        };

        _repository.Add(order);
        await _eventPublisher.PublishAsync(
            new OrderCreated
            {
                OrderId = order.OrderId,
                CustomerName = order.CustomerName,
                CustomerEmail = order.CustomerEmail,
                TotalAmount = order.TotalAmount,
                CreatedAt = order.CreatedAt,
            },
            cancellationToken);

        await _repository.SaveChangesAsync(cancellationToken);


        return ToViewModel(order);
    }

    /// <inheritdoc />
    public async Task<OrderCancelResult> CancelOrderByIdAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        await _repository.BeginTransactionAsync(cancellationToken);

        try
        {
            var order = await _repository.GetByIdForUpdateAsync(id, cancellationToken);

            if (order is null)
            {
                await _repository.RollbackTransactionAsync(cancellationToken);

                return OrderCancelResult.NotFound;
            }

            if (order.Status == OrderStatus.CancellationRequested)
            {
                await _repository.RollbackTransactionAsync(cancellationToken);

                return OrderCancelResult.CancellationRequested;
            }

            if (order.RequestCancellation())
            {
                await _eventPublisher.PublishAsync(
                    new OrderCancellationRequested { OrderId = order.OrderId },
                    cancellationToken);

                await _repository.SaveChangesAsync(cancellationToken);
                await _repository.CommitTransactionAsync(cancellationToken);

                return OrderCancelResult.CancellationRequested;
            }

            var outcome = order.CancelOrder();

            if (outcome == CancelOutcome.AlreadyDelivered)
            {
                await _repository.RollbackTransactionAsync(cancellationToken);

                return OrderCancelResult.AlreadyDelivered;
            }

            if (outcome == CancelOutcome.AlreadyCancelled)
            {
                await _repository.RollbackTransactionAsync(cancellationToken);

                return OrderCancelResult.Cancelled;
            }

            await _eventPublisher.PublishAsync(new OrderCancelled { OrderId = order.OrderId }, cancellationToken);

            await _repository.SaveChangesAsync(cancellationToken);
            await _repository.CommitTransactionAsync(cancellationToken);
        }
        catch
        {
            await _repository.RollbackTransactionAsync(CancellationToken.None);
            throw;
        }

        return OrderCancelResult.Cancelled;
    }

    /// <inheritdoc />
    public async Task<bool> TryReserveDeliveryAsync(Guid orderId, CancellationToken cancellationToken)
    {
        return await _repository.TryReserveDeliveryAsync(orderId, cancellationToken);
    }

    /// <inheritdoc />
    public Task ApplyDeliveryStatusAsync(
        Guid orderId,
        OrderStatus targetStatus,
        CancellationToken cancellationToken)
    {
        if (targetStatus != OrderStatus.Delivered && targetStatus != OrderStatus.InDelivery &&
            targetStatus != OrderStatus.Cancelled)
        {
            throw new ArgumentOutOfRangeException();
        }

        return _repository.ApplyDeliveryStatusAsync(orderId, targetStatus, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<OrderUpdateResult> UpdateOrderAsync(
        Guid id,
        OrderUpsertModel request,
        CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(request, cancellationToken);

        await _repository.BeginTransactionAsync(cancellationToken);

        try
        {
            var order = await _repository.GetByIdForUpdateAsync(id, cancellationToken);

            if (order is null)
            {
                await _repository.RollbackTransactionAsync(cancellationToken);

                return new OrderUpdateResult(OrderUpdateOutcome.NotFound, null);
            }

            if (order.Status == OrderStatus.Delivered || order.Status == OrderStatus.Cancelled)
            {
                await _repository.RollbackTransactionAsync(cancellationToken);

                return new OrderUpdateResult(OrderUpdateOutcome.StatusConflict, null);
            }

            order.CustomerName = request.CustomerName;
            order.CustomerEmail = request.CustomerEmail;
            order.TotalAmount = request.TotalAmount;

            await _repository.SaveChangesAsync(cancellationToken);
            await _repository.CommitTransactionAsync(cancellationToken);


            return new OrderUpdateResult(OrderUpdateOutcome.Updated, ToViewModel(order));
        }
        catch
        {
            await _repository.RollbackTransactionAsync(CancellationToken.None);
            throw;
        }
    }


    private static OrderViewModel ToViewModel(Order order)
    {
        return new OrderViewModel
        {
            OrderId = order.OrderId,
            AuthorId = order.AuthorId,
            CustomerName = order.CustomerName,
            CustomerEmail = order.CustomerEmail,
            TotalAmount = order.TotalAmount,
            CreatedAt = order.CreatedAt,
            Status = order.Status,
        };
    }
}
