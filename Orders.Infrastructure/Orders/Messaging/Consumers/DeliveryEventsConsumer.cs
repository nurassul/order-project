using MassTransit;
using Orders.Application.Orders.Services;
using Orders.Contracts.Deliveries;
using Orders.Domain.Orders;

namespace Orders.Infrastructure.Orders.Messaging.Consumers;

/// <summary>
/// Обновляет статус заказа по событиям доставки.
/// </summary>
public class DeliveryEventsConsumer : IConsumer<DeliveryStarted>, IConsumer<DeliveryCompleted>,
    IConsumer<DeliveryCancelled>
{

    private readonly IOrderService _orderService;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="DeliveryEventsConsumer"/>.
    /// </summary>
    /// <param name="orderService">Сервис изменения статуса заказа.</param>
    public DeliveryEventsConsumer(IOrderService orderService)
    {
        _orderService = orderService;
    }


    /// <summary>
    /// Переводит активный заказ в состояние InDelivery.
    /// </summary>
    /// <param name="context">Сообщение доставки и контекст его обработки.</param>
    /// <returns>Задача обновления статуса заказа.</returns>
    public Task Consume(ConsumeContext<DeliveryStarted> context)
    {
        return _orderService.ApplyDeliveryStatusAsync(
            context.Message.OrderId, OrderStatus.InDelivery, context.CancellationToken);
    }

    /// <summary>
    /// Помечает активный заказ как доставленный.
    /// </summary>
    /// <param name="context">Сообщение доставки и контекст его обработки.</param>
    /// <returns>Задача обновления статуса заказа.</returns>
    public Task Consume(ConsumeContext<DeliveryCompleted> context)
    {
        return _orderService.ApplyDeliveryStatusAsync(
            context.Message.OrderId, OrderStatus.Delivered, context.CancellationToken);
    }

    /// <summary>
    /// Отменяет активный заказ.
    /// </summary>
    /// <param name="context">Сообщение доставки и контекст его обработки.</param>
    /// <returns>Задача обновления статуса заказа.</returns>
    public Task Consume(ConsumeContext<DeliveryCancelled> context)
    {
        return _orderService.ApplyDeliveryStatusAsync(
            context.Message.OrderId, OrderStatus.Cancelled, context.CancellationToken);
    }
}
