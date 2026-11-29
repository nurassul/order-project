using MassTransit;
using Orders.Application.Orders.Services;
using Orders.Contracts.Deliveries;
using Orders.Domain.Orders;

namespace Orders.Infrastructure.Orders.Messaging.Consumers;

/// <summary>
///
/// </summary>
public class DeliveryEventsConsumer : IConsumer<DeliveryStarted>, IConsumer<DeliveryCompleted>,
    IConsumer<DeliveryCancelled>
{

    private readonly IOrderService _orderService;

    /// <summary>
    ///
    /// </summary>
    /// <param name="orderService"></param>
    public DeliveryEventsConsumer(IOrderService orderService)
    {
        _orderService = orderService;
    }


    /// <summary>
    ///
    /// </summary>
    /// <param name="context"></param>
    /// <returns></returns>
    public Task Consume(ConsumeContext<DeliveryStarted> context)
    {
        return _orderService.ApplyDeliveryStatusAsync(
            context.Message.OrderId, OrderStatus.InDelivery, context.CancellationToken);
    }

    /// <summary>
    ///
    /// </summary>
    /// <param name="context"></param>
    /// <returns></returns>
    public Task Consume(ConsumeContext<DeliveryCompleted> context)
    {
        return _orderService.ApplyDeliveryStatusAsync(
            context.Message.OrderId, OrderStatus.Delivered, context.CancellationToken);
    }

    /// <summary>
    ///
    /// </summary>
    /// <param name="context"></param>
    /// <returns></returns>
    public Task Consume(ConsumeContext<DeliveryCancelled> context)
    {
        return _orderService.ApplyDeliveryStatusAsync(
            context.Message.OrderId, OrderStatus.Cancelled, context.CancellationToken);
    }
}
