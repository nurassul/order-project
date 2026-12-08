using Deliveries.Application.Deliveries.Repositories;
using Microsoft.Extensions.Logging;
using Orders.Contracts.Deliveries;

namespace Deliveries.Application.Deliveries.Jobs;

/// <summary>
///
/// </summary>
public class DailyDeliveryReportJob
{
    private readonly IDeliveryRepository _deliveryRepository;

    private readonly ILogger<DailyDeliveryReportJob> _logger;

    /// <summary>
    ///
    /// </summary>
    /// <param name="deliveryRepository"></param>
    public DailyDeliveryReportJob(IDeliveryRepository deliveryRepository, ILogger<DailyDeliveryReportJob> logger)
    {
        _deliveryRepository = deliveryRepository;
        _logger = logger;
    }


    /// <summary>
    ///
    /// </summary>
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
