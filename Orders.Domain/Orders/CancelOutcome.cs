namespace Orders.Domain.Orders;

public enum CancelOutcome
{
    CancelledNow,
    AlreadyCancelled,
    AlreadyDelivered
}
