using Deliveries.Application.Deliveries.Services;
using MassTransit;
using Orders.Contracts.Orders;

namespace Deliveries.Infrastructure.Deliveries.Messaging.Consumers;

/// <summary>
///
/// </summary>
public class OrderCancelledConsumer : IConsumer<OrderCancelled>
{

    private readonly IDeliveryService _deliveryService;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="OrderCancelledConsumer"/>.
    /// </summary>
    /// <param name="deliveryService"></param>
    public OrderCancelledConsumer(IDeliveryService deliveryService)
    {
        _deliveryService = deliveryService;
    }

    public Task Consume(ConsumeContext<OrderCancelled> context)
    {
        return _deliveryService.CancelForOrderAsync(context.Message.OrderId, context.CancellationToken);
    }
}
