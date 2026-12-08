using MassTransit;
using Orders.Contracts.Deliveries;

namespace Orders.Api.Jobs;

/// <summary>
/// Отправляет из Orders команду на расчёт отчёта за предыдущие сутки UTC.
/// </summary>
public class RequestDailyDeliveryReportJob
{
    private readonly IBus _bus;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="RequestDailyDeliveryReportJob"/>.
    /// </summary>
    /// <param name="bus">Шина для отправки команды в Deliveries.</param>
    public RequestDailyDeliveryReportJob(IBus bus)
    {
        _bus = bus;
    }

    /// <summary>
    /// Отправляет команду в очередь delivery-daily-reports.
    /// </summary>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Задача, представляющая выполнение операции.</returns>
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
