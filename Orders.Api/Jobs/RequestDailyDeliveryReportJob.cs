using MassTransit;
using Orders.Contracts.Deliveries;

namespace Orders.Api.Jobs;

/// <summary>
///
/// </summary>
public class RequestDailyDeliveryReportJob
{
    private readonly IBus _bus;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="RequestDailyDeliveryReportJob"/>.
    /// </summary>
    /// <param name="bus"></param>
    public RequestDailyDeliveryReportJob(IBus bus)
    {
        _bus = bus;
    }

    /// <summary>
    ///
    /// </summary>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1));

        var endpoint = await _bus.GetSendEndpoint(new Uri("queue:delivery-daily-reports"));

        await endpoint.Send(
            new GenerateDailyDeliveryReport
            {
                ReportDate = date,
            },
            cancellationToken);
    }
}
