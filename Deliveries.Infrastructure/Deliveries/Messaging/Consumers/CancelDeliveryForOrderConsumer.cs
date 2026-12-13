using Deliveries.Application.Deliveries.Services;
using MassTransit;
using Orders.Contracts.Deliveries;
using Orders.Contracts.Orders;

namespace Deliveries.Infrastructure.Deliveries.Messaging.Consumers;

public class CancelDeliveryForOrderConsumer : IConsumer<CancelDeliveryForOrder>
{
    private readonly IDeliveryService _deliveryService;

    public CancelDeliveryForOrderConsumer(IDeliveryService deliveryService)
    {
        _deliveryService = deliveryService;
    }

    public Task Consume(ConsumeContext<CancelDeliveryForOrder> context)
    {
        return _deliveryService.HandleCancellationRequestAsync(context.Message.OrderId, context.CancellationToken);
    }
}
