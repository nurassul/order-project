namespace Orders.Contracts.Deliveries;

/// <summary>
/// Запрашивает расчёт суточного отчёта в Deliveries.
/// </summary>
public class GenerateDailyDeliveryReport
{
    /// <summary>
    /// Календарная дата отчёта в UTC.
    /// </summary>
    public DateOnly ReportDate { get; init; }
}
