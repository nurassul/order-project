namespace Deliveries.Application.Deliveries.Models;

/// <summary>
/// Сводка по доставкам, завершённым за отчётные сутки UTC.
/// </summary>
public class DailyDeliveryReport
{
    /// <summary>
    /// Количество вручённых доставок.
    /// </summary>
    public int DeliveredCount { get; init; }


    /// <summary>
    /// Количество отменённых доставок.
    /// </summary>
    public int CancelledCount { get; init; }

    /// <summary>
    /// Среднее время от создания до вручения. При отсутствии вручений значение равно null.
    /// </summary>
    public TimeSpan? AverageDeliveryTime { get; init; }
}
