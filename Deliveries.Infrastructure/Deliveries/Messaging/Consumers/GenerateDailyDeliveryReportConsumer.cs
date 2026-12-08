using Deliveries.Application.Deliveries.Jobs;
using MassTransit;
using Orders.Contracts.Deliveries;

namespace Deliveries.Infrastructure.Deliveries.Messaging.Consumers;

/// <summary>
/// Принимает команду из очереди delivery-daily-reports.
/// </summary>
public class GenerateDailyDeliveryReportConsumer : IConsumer<GenerateDailyDeliveryReport>
{
    private readonly DailyDeliveryReportJob _deliveryReportJob;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="GenerateDailyDeliveryReportConsumer"/>.
    /// </summary>
    /// <param name="deliveryReportJob">Задача расчёта отчёта.</param>
    public GenerateDailyDeliveryReportConsumer(DailyDeliveryReportJob deliveryReportJob)
    {
        _deliveryReportJob = deliveryReportJob;
    }

    /// <summary>
    /// Передаёт команду и токен отмены задаче расчёта отчёта.
    /// </summary>
    /// <param name="context">Контекст сообщения с датой отчёта и токеном отмены.</param>
    /// <returns>Задача, представляющая выполнение операции.</returns>
    public async Task Consume(ConsumeContext<GenerateDailyDeliveryReport> context)
    {
        await _deliveryReportJob.RunAsync(context.Message, context.CancellationToken);
    }
}
