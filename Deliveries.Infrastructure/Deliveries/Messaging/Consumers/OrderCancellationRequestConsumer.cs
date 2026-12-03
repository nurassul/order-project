using Deliveries.Application.Deliveries.Services;
using MassTransit;
using Orders.Contracts.Orders;

namespace Deliveries.Infrastructure.Deliveries.Messaging.Consumers;

/// <summary>
/// Обрабатывает запросы на отмену доставки заказа.
/// </summary>
public class OrderCancellationRequestConsumer : IConsumer<OrderCancellationRequested>
{

    private readonly IDeliveryService _deliveryService;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="OrderCancellationRequestConsumer"/>.
    /// </summary>
    /// <param name="deliveryService">Сервис доставки.</param>
    public OrderCancellationRequestConsumer(IDeliveryService deliveryService)
    {
        _deliveryService = deliveryService;
    }

    /// <summary>
    /// Передаёт идентификатор заказа и токен отмены сервису доставки.
    /// </summary>
    /// <param name="context">Контекст сообщения с запросом на отмену.</param>
    /// <returns>Задача обработки запроса на отмену.</returns>
    public Task Consume(ConsumeContext<OrderCancellationRequested> context)
    {
        return _deliveryService.HandleCancellationRequestAsync(context.Message.OrderId, context.CancellationToken);
    }
}
