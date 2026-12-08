using Deliveries.Application.Deliveries.Models;
using Grpc.Core;
using Orders.Contracts.Grpc;

namespace Deliveries.Application.Deliveries.Services;

/// <summary>
/// Дополняет данные доставки суммой и статусом заказа через gRPC.
/// </summary>
/// <param name="deliveryService">Сервис чтения доставки.</param>
/// <param name="ordersGrpcClient">Клиент gRPC для чтения заказа.</param>
public sealed class DeliveryDetailsService(
    IDeliveryService deliveryService,
    OrdersGrpc.OrdersGrpcClient ordersGrpcClient)
{
    /// <summary>Читает заказ по gRPC с дедлайном три секунды и формирует карточку доставки.</summary>
    /// <returns>Карточка или null, если доставка отсутствует.</returns>
    public async Task<DeliveryDetailsViewModel?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var res = await deliveryService.GetByIdAsync(id, cancellationToken);

        if (res is null)
        {
            return null;
        }

        var order = await ordersGrpcClient.GetOrderByIdAsync(
            new GetOrderByIdRequest { OrderId = res.OrderId.ToString() },
            deadline: DateTime.UtcNow.AddSeconds(3),
            cancellationToken: cancellationToken
        );


        return new DeliveryDetailsViewModel
        {
            DeliveryId = res.DeliveryId,
            OrderId = res.OrderId,
            CustomerName = res.CustomerName,
            CustomerEmail = res.CustomerEmail,
            Status = res.Status,
            CreatedAt = res.CreatedAt,
            OrderTotalAmount = order.TotalAmount,
            OrderStatus = order.Status,
        };
    }
}
