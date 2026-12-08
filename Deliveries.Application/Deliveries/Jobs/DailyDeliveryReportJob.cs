using Deliveries.Application.Deliveries.Repositories;
using Microsoft.Extensions.Logging;
using Orders.Contracts.Deliveries;

namespace Deliveries.Application.Deliveries.Jobs;

/// <summary>
/// Рассчитывает суточный отчёт по доставкам и записывает его в структурированный лог.
/// </summary>
public class DailyDeliveryReportJob
{
    private readonly IDeliveryRepository _deliveryRepository;

    private readonly ILogger<DailyDeliveryReportJob> _logger;

    /// <summary>
    /// Создаёт задачу с репозиторием доставок и логгером.
    /// </summary>
    /// <param name="deliveryRepository">Репозиторий для выборки доставок за отчётный период.</param>
    /// <param name="logger">Логгер суточных отчётов.</param>
    public DailyDeliveryReportJob(IDeliveryRepository deliveryRepository, ILogger<DailyDeliveryReportJob> logger)
    {
        _deliveryRepository = deliveryRepository;
        _logger = logger;
    }


    /// <summary>
    /// Собирает отчёт за указанную в команде календарную дату в UTC.
    /// </summary>
    /// <param name="reportDate">Команда с датой отчёта в UTC.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    public async Task RunAsync(GenerateDailyDeliveryReport reportDate, CancellationToken cancellationToken)
    {
        var fromUtc = reportDate.ReportDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var toUtc = fromUtc.AddDays(1);

        var report = await _deliveryRepository.GetDailyReportAsync(fromUtc, toUtc, cancellationToken);

        _logger.LogInformation(
            "Отчет по {ReportDate}: DeliveredCount={DeliveredCount},CancelledCount={CancelledCount}, AverageDeliveryTime={AverageDeliveryTime}",
            reportDate.ReportDate,
            report.DeliveredCount,
            report.CancelledCount,
            report.AverageDeliveryTime
        );
    }
}
