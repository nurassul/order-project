using Deliveries.Application.Deliveries.Services;
using MassTransit;
using Orders.Contracts.Orders;

namespace Deliveries.Infrastructure.Deliveries.Messaging.Consumers;

/// <summary>
/// Обрабатывает отмену заказа и отменяет его незавершённую доставку.
/// </summary>
public class OrderCancelledConsumer : IConsumer<OrderCancelled>
{

    private readonly IDeliveryService _deliveryService;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="OrderCancelledConsumer"/>.
    /// </summary>
    /// <param name="deliveryService">Сервис управления доставками.</param>
    public OrderCancelledConsumer(IDeliveryService deliveryService)
    {
        _deliveryService = deliveryService;
    }

    /// <inheritdoc />
    public Task Consume(ConsumeContext<OrderCancelled> context)
    {
        return _deliveryService.CancelForOrderAsync(context.Message.OrderId, context.CancellationToken);
    }
}
