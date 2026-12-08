using Deliveries.Application.Deliveries.Jobs;
using MassTransit;
using Orders.Contracts.Deliveries;

namespace Deliveries.Infrastructure.Deliveries.Messaging.Consumers;

/// <summary>
///
/// </summary>
public class GenerateDailyDeliveryReportConsumer : IConsumer<GenerateDailyDeliveryReport>
{
    private readonly DailyDeliveryReportJob _deliveryReportJob;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="GenerateDailyDeliveryReportConsumer"/>.
    /// </summary>
    /// <param name="deliveryReportJob"></param>
    public GenerateDailyDeliveryReportConsumer(DailyDeliveryReportJob deliveryReportJob)
    {
        _deliveryReportJob = deliveryReportJob;
    }

    /// <summary>
    ///
    /// </summary>
    /// <param name="context"></param>
    /// <returns></returns>
    public async Task Consume(ConsumeContext<GenerateDailyDeliveryReport> context)
    {
        await _deliveryReportJob.RunAsync(context.Message, context.CancellationToken);
    }
}
