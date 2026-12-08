using MassTransit;
using Orders.Application.Orders.Services;
using Orders.Contracts.Deliveries;
using Orders.Domain.Orders;

namespace Orders.Infrastructure.Orders.Messaging.Sagas;

/// <summary>
///
/// </summary>
public class ApplyDeliveryCancelledActivity : IStateMachineActivity<OrderState, DeliveryCancelled>
{
    private readonly IOrderService _orderService;

    /// <summary>
    ///
    /// </summary>
    /// <param name="orderService"></param>
    public ApplyDeliveryCancelledActivity(IOrderService orderService)
    {
        _orderService = orderService;
    }


    /// <inheritdoc />
    public void Probe(ProbeContext context)
    {
        context.CreateScope("apply-delivery-cancelled");
    }

    /// <inheritdoc />
    public void Accept(StateMachineVisitor visitor)
    {
        visitor.Visit(this);
    }

    /// <inheritdoc />
    public async Task Execute(
        BehaviorContext<OrderState, DeliveryCancelled> context,
        IBehavior<OrderState, DeliveryCancelled> next)
    {
        await _orderService.ApplyDeliveryStatusAsync(
            context.Message.OrderId,
            OrderStatus.Cancelled,
            context.CancellationToken);

        await next.Execute(context);
    }

    public Task Faulted<TException>(
        BehaviorExceptionContext<OrderState, DeliveryCancelled, TException> context,
        IBehavior<OrderState, DeliveryCancelled> next)
        where TException : Exception
    {
        return next.Faulted(context);
    }
}

