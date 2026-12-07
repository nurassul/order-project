using MassTransit;
using Orders.Application.Orders.Services;
using Orders.Contracts.Deliveries;
using Orders.Domain.Orders;

namespace Orders.Infrastructure.Orders.Messaging.Sagas;

/// <summary>
///
/// </summary>
public class ApplyDeliveryStartedActivity : IStateMachineActivity<OrderState, DeliveryStarted>
{
    private readonly IOrderService _orderService;

    public ApplyDeliveryStartedActivity(IOrderService orderService)
    {
        _orderService = orderService;
    }


    public void Probe(ProbeContext context)
    {
        context.CreateScope("apply-delivery-started");
    }

    public void Accept(StateMachineVisitor visitor)
    {
        visitor.Visit(this);
    }

    public async Task Execute(
        BehaviorContext<OrderState, DeliveryStarted> context,
        IBehavior<OrderState, DeliveryStarted> next)
    {
        await _orderService.ApplyDeliveryStatusAsync(
            context.Message.OrderId,
            OrderStatus.InDelivery,
            context.CancellationToken);

        await next.Execute(context);
    }

    public Task Faulted<TException>(
        BehaviorExceptionContext<OrderState, DeliveryStarted, TException> context,
        IBehavior<OrderState, DeliveryStarted> next)
        where TException : Exception
    {
        return next.Faulted(context);
    }
}
