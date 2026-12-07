using MassTransit;
using Orders.Application.Orders.Services;
using Orders.Contracts.Deliveries;
using Orders.Domain.Orders;

namespace Orders.Infrastructure.Orders.Messaging.Sagas;

/// <summary>
///
/// </summary>
public class ApplyDeliveryCompletedActivity : IStateMachineActivity<OrderState, DeliveryCompleted>
{

    private readonly IOrderService _orderService;

    /// <summary>
    ///
    /// </summary>
    /// <param name="orderService"></param>
    public ApplyDeliveryCompletedActivity(IOrderService orderService)
    {
        _orderService = orderService;
    }

    /// <inheritdoc />
    public void Probe(ProbeContext context)
    {
        context.CreateScope("apply-delivery-completed");
    }

    /// <inheritdoc />
    public void Accept(StateMachineVisitor visitor)
    {
        visitor.Visit(this);
    }

    /// <inheritdoc />
    public async Task Execute(BehaviorContext<OrderState, DeliveryCompleted> context, IBehavior<OrderState, DeliveryCompleted> next)
    {
        await _orderService.ApplyDeliveryStatusAsync(
            context.Message.OrderId,
            OrderStatus.Delivered,
            context.CancellationToken);

        await next.Execute(context);
    }

    /// <inheritdoc />
    public Task Faulted<TException>(BehaviorExceptionContext<OrderState, DeliveryCompleted, TException> context, IBehavior<OrderState, DeliveryCompleted> next) where TException : Exception
    {
        return next.Faulted(context);
    }
}
