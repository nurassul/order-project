using MassTransit;
using Orders.Contracts.Deliveries;
using Orders.Contracts.Orders;

namespace Orders.Infrastructure.Orders.Messaging.Sagas;

/// <summary>
///
/// </summary>
public class OrderStateMachine : MassTransitStateMachine<OrderState>
{
    /// <summary>
    ///
    /// </summary>
    public State Created { get; private set; } = null!;

    /// <summary>
    ///
    /// </summary>
    public State InDelivery { get; private set; } = null!;

    /// <summary>
    ///
    /// </summary>
    public State Delivered { get; private set; } = null!;

    /// <summary>
    ///
    /// </summary>
    public State Cancelled { get; private set; } = null!;

    /// <summary>
    ///
    /// </summary>
    public Event<OrderCreated> OrderCreated { get; private set; } = null!;


    /// <summary>
    ///
    /// </summary>
    public Event<DeliveryStarted> DeliveryStarted { get; private set; } = null!;

    /// <summary>
    ///
    /// </summary>
    public Event<DeliveryCompleted> DeliveryCompleted { get; private set; } = null!;


    /// <summary>
    ///
    /// </summary>
    public Event<DeliveryCancelled> DeliveryCancelled { get; private set; } = null!;


    /// <summary>
    ///
    /// </summary>
    public Event<OrderCancelled> OrderCancelled { get; private set; } = null!;

    /// <summary>
    ///
    /// </summary>
    public Schedule<OrderState, OrderDeliveryStartTimeout> DeliveryStartTimeout { get; private set; } = null!;


    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="OrderStateMachine"/>.
    /// </summary>
    public OrderStateMachine()
    {
        InstanceState(order => order.CurrentState);

        Schedule(
            () => DeliveryStartTimeout,
            state => state.DeliveryStartTimeoutTokenId,
            config =>
            {
                config.Delay = TimeSpan.FromMinutes(5);
                config.Received = e => e.CorrelateById(ctx => ctx.Message.OrderId);
            }
        );

        Event(
            () => OrderCreated,
            e =>
                e.CorrelateById(ctx => ctx.Message.OrderId));
        Event(
            () => DeliveryStarted,
            e =>
                e.CorrelateById(ctx => ctx.Message.OrderId));
        Event(
            () => DeliveryCompleted,
            e =>
                e.CorrelateById(ctx => ctx.Message.OrderId));
        Event(
            () => DeliveryCancelled,
            e =>
                e.CorrelateById(ctx => ctx.Message.OrderId));
        Event(
            () => OrderCancelled,
            e =>
                e.CorrelateById(ctx => ctx.Message.OrderId));

        Initially(
            When(OrderCreated)
                .Schedule(DeliveryStartTimeout, ctx => new OrderDeliveryStartTimeout
                {
                    OrderId = ctx.Message.OrderId,
                })
                .TransitionTo(Created),
            When(OrderCancelled).TransitionTo(Cancelled)
        );
        During(
            Created,
            Ignore(OrderCreated),
            When(DeliveryStartTimeout.Received)
                .Activity(x => x.OfType<ApplyDeliveryStartTimeoutActivity>())
                .Publish(ctx => new OrderCancelled { OrderId = ctx.Message.OrderId })
                .TransitionTo(Cancelled),
            When(DeliveryStarted)
                .Activity(x => x.OfType<ApplyDeliveryStartedActivity>())
                .TransitionTo(InDelivery)
        );

        During(
            InDelivery,
            Ignore(OrderCreated),
            Ignore(DeliveryStarted),
            When(DeliveryCompleted)
                .Activity(x => x.OfType<ApplyDeliveryCompletedActivity>())
                .TransitionTo(Delivered));

        During(
            Created,
            InDelivery,
            When(DeliveryCancelled)
                .Activity(x => x.OfType<ApplyDeliveryCancelledActivity>())
                .TransitionTo(Cancelled),
            When(OrderCancelled).TransitionTo(Cancelled)
        );

        During(
            Cancelled,
            Ignore(OrderCreated),
            Ignore(OrderCancelled),
            Ignore(DeliveryCancelled),
            Ignore(DeliveryStarted)
        );

        During(
            Delivered,
            Ignore(OrderCreated),
            Ignore(DeliveryCompleted));

        During(
            InDelivery,
            Delivered,
            Cancelled,
            Ignore(DeliveryStartTimeout.Received));
    }
}
