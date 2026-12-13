using MassTransit;
using Orders.Application.Orders.Services;
using Orders.Contracts.Deliveries;
using Orders.Contracts.Orders;
using Orders.Domain.Orders;

namespace Orders.Infrastructure.Orders.Messaging.Sagas;

public class RejectCancellationForDeliveredOrderActivity : IStateMachineActivity<OrderState, OrderCancellationRequested>
{
    private readonly IOrderService _orderService;

    public RejectCancellationForDeliveredOrderActivity(IOrderService orderService)
    {
        _orderService = orderService;
    }


    public void Probe(ProbeContext context)
    {
        context.CreateScope("reject-cancellation-for-delivered-order");
    }

    public void Accept(StateMachineVisitor visitor)
    {
        visitor.Visit(this);
    }

    public async Task Execute(BehaviorContext<OrderState, OrderCancellationRequested> context, IBehavior<OrderState, OrderCancellationRequested> next)
    {
        await _orderService.ApplyDeliveryStatusAsync(
            context.Message.OrderId,
            OrderStatus.Delivered,
            context.CancellationToken);
        await next.Execute(context);
    }

    public Task Faulted<TException>(BehaviorExceptionContext<OrderState, OrderCancellationRequested, TException> context, IBehavior<OrderState, OrderCancellationRequested> next) where TException : Exception
    {
        return next.Faulted(context);
    }
}
