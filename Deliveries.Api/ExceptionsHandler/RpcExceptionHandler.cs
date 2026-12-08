using Grpc.Core;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Deliveries.Api.ExceptionsHandler;

/// <summary>Преобразует недоступность Orders и истечение дедлайна gRPC в HTTP-ответы 503 и 504.</summary>
public class RpcExceptionHandler : IExceptionHandler
{
    /// <inheritdoc />
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is not RpcException rpcException)
        {
            return false;
        }

        ProblemDetails problemDetails;

        switch (rpcException.StatusCode)
        {
            case StatusCode.Unavailable:
                problemDetails = new ProblemDetails
                {
                    Status = StatusCodes.Status503ServiceUnavailable,
                    Title = "Сервис заказов недоступен.",
                };
                break;

            case StatusCode.DeadlineExceeded:
                problemDetails = new ProblemDetails
                {
                    Status = StatusCodes.Status504GatewayTimeout,
                    Title = "Сервис заказов вовремя не ответил.",
                };
                break;
            default:
                return false;
        }

        httpContext.Response.StatusCode = problemDetails.Status.Value;
        await httpContext.Response.WriteAsJsonAsync(
            problemDetails,
            options: null,
            contentType: "application/problem+json",
            cancellationToken: cancellationToken);

        return true;
    }
}
