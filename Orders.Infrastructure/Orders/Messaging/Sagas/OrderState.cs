using MassTransit;

namespace Orders.Infrastructure.Orders.Messaging.Sagas;

/// <summary>
///
/// </summary>
public class OrderState : SagaStateMachineInstance
{
    /// <summary>
    ///
    /// </summary>
    public Guid CorrelationId { get; set; }

    /// <summary>
    ///
    /// </summary>
    public Guid? DeliveryStartTimeoutTokenId { get; set; }

    /// <summary>
    ///
    /// </summary>
    public string CurrentState { get; set; } = string.Empty;
}
