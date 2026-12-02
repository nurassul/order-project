using Deliveries.Application.Deliveries.Services;
using MassTransit;
using Orders.Contracts.Orders;

namespace Deliveries.Infrastructure.Deliveries.Messaging.Consumers;

/// <summary>
///
/// </summary>
public class OrderCancellationRequestConsumer : IConsumer<OrderCancellationRequested>
{

    private readonly IDeliveryService _deliveryService;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="OrderCancellationRequestConsumer"/>.
    /// </summary>
    /// <param name="deliveryService"></param>
    public OrderCancellationRequestConsumer(IDeliveryService deliveryService)
    {
        _deliveryService = deliveryService;
    }

    /// <summary>
    ///
    /// </summary>
    /// <param name="context"></param>
    /// <returns></returns>
    /// <exception cref="NotImplementedException"></exception>
    public Task Consume(ConsumeContext<OrderCancellationRequested> context)
    {
        return _deliveryService.HandleCancellationRequestAsync(context.Message.OrderId, context.CancellationToken);
    }
}
