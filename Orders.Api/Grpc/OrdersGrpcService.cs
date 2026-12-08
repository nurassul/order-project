using System.Globalization;
using Grpc.Core;
using Orders.Application.Orders.Services;
using Orders.Contracts.Grpc;

namespace Orders.Api.Grpc;

/// <summary>
///
/// </summary>
public sealed class OrdersGrpcService(IOrderService orderService)
    : OrdersGrpc.OrdersGrpcBase
{
    public override async Task<GetOrderByIdResponse> GetOrderById(GetOrderByIdRequest request,
        ServerCallContext context)
    {
        if (!Guid.TryParse(request.OrderId, out var orderId))
        {
            throw new RpcException(
                new Status(StatusCode.InvalidArgument, "OrderId должен быть GUID."));
        }

        var order = await orderService.GetOrderByIdAsync(
            orderId,
            context.CancellationToken);

        if (order is null)
        {
            throw new RpcException(
                new Status(StatusCode.NotFound, "Заказ не найден."));
        }

        return new GetOrderByIdResponse
        {
            OrderId = order.OrderId.ToString(),
            CustomerName = order.CustomerName,
            Status = order.Status.ToString(),
            TotalAmount = order.TotalAmount.ToString(CultureInfo.InvariantCulture),
        };
    }
}
