using MassTransit;
using Orders.Application.Orders.Services;
using Orders.Contracts.Orders;
using Orders.Domain.Orders;

namespace Orders.Infrastructure.Orders.Messaging.Sagas;

/// <summary>
///
/// </summary>
public class ApplyDeliveryStartTimeoutActivity : IStateMachineActivity<OrderState, OrderDeliveryStartTimeout>
{
    private readonly IOrderService _orderService;

    /// <summary>
    ///
    /// </summary>
    /// <param name="orderService"></param>
    public ApplyDeliveryStartTimeoutActivity(IOrderService orderService)
    {
        _orderService = orderService;
    }


    /// <inheritdoc />
    public void Probe(ProbeContext context)
    {
        context.CreateScope("apply-delivery-start-timeout");
    }

    /// <inheritdoc />
    public void Accept(StateMachineVisitor visitor)
    {
        visitor.Visit(this);
    }

    /// <inheritdoc />
    public async Task Execute(
        BehaviorContext<OrderState, OrderDeliveryStartTimeout> context,
        IBehavior<OrderState, OrderDeliveryStartTimeout> next)
    {
        await _orderService.ApplyDeliveryStatusAsync(
            context.Message.OrderId,
            OrderStatus.Cancelled,
            context.CancellationToken);

        await next.Execute(context);
    }

    public Task Faulted<TException>(
        BehaviorExceptionContext<OrderState, OrderDeliveryStartTimeout, TException> context,
        IBehavior<OrderState, OrderDeliveryStartTimeout> next)
        where TException : Exception
    {
        return next.Faulted(context);
    }
}
