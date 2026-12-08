using Deliveries.Application.Deliveries.Services;
using MassTransit;
using Microsoft.Extensions.Logging;
using Orders.Contracts.Orders;

namespace Deliveries.Infrastructure.Deliveries.Messaging.Consumers;

/// <summary>
/// Обрабатывает OrderCreated и создаёт доставку, если заказ не был отменён
/// </summary>
public class OrderCreatedConsumer : IConsumer<OrderCreated>
{
    private readonly ILogger<OrderCreatedConsumer> _logger;

    private readonly IDeliveryService _deliveryService;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="OrderCreatedConsumer"/>.
    /// </summary>
    /// <param name="logger">Средство логирования обработки событий.</param>
    /// <param name="deliveryService">Сервис создания и чтения доставок.</param>
    public OrderCreatedConsumer(
        ILogger<OrderCreatedConsumer> logger,
        IDeliveryService deliveryService)
    {
        _logger = logger;
        _deliveryService = deliveryService;
    }

    /// <inheritdoc/>
    public async Task Consume(ConsumeContext<OrderCreated> context)
    {
        var message = context.Message;

        var deliveryId = await _deliveryService.CreateForOrderAsync(
            message.OrderId,
            message.CustomerName,
            message.CustomerEmail,
            context.CancellationToken);

        if (deliveryId is null)
        {
            _logger.LogInformation(
                "Создание доставки для заказа {OrderId} пропущено",
                message.OrderId);
            return;
        }


        _logger.LogInformation(
            "Создана доставка {DeliveryId} для заказа {OrderId}",
            deliveryId,
            message.OrderId);
    }
}
