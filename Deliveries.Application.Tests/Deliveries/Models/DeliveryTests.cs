using Deliveries.Domain.Exceptions;
using Deliveries.Domain.Models;
using Deliveries.Domain.Models.Enums;
using FluentAssertions;

namespace Deliveries.Application.Tests.Deliveries.Models;

public class DeliveryTests
{
    [Fact]
    public void StartDeliveryTest()
    {
        var delivery = CreateDelivery(DeliveryStatus.Pending);

        delivery.StartDelivery();

        delivery.Status.Should()
            .Be(DeliveryStatus.InTransit);
        delivery.FinishedAt.Should()
            .BeNull();
    }

    [Theory]
    [InlineData(DeliveryStatus.InTransit)]
    [InlineData(DeliveryStatus.Delivered)]
    [InlineData(DeliveryStatus.Cancelled)]
    public void StartDeliveryWithIncorrectStatus(DeliveryStatus initialStatus)
    {
        var delivery = CreateDelivery(initialStatus);

        Action action = () => delivery.StartDelivery();

        action.Should()
            .Throw<InvalidDeliveryStatusException>();
        delivery.Status.Should()
            .Be(initialStatus);
    }


    [Fact]
    public void ConfirmDeliveryWithInTransitStatus()
    {
        var delivery = CreateDelivery(DeliveryStatus.InTransit);

        delivery.ConfirmDelivery();

        delivery.Status.Should()
            .Be(DeliveryStatus.Delivered);
        delivery.FinishedAt.Should()
            .NotBeNull();
        delivery.FinishedAt.Value.Kind.Should()
            .Be(DateTimeKind.Utc);
    }


    [Theory]
    [InlineData(DeliveryStatus.Pending)]
    [InlineData(DeliveryStatus.Delivered)]
    [InlineData(DeliveryStatus.Cancelled)]
    public void ConfirmDeliveryWithIncorrectStatus(DeliveryStatus initialStatus)
    {
        var delivery = CreateDelivery(initialStatus);

        Action action = () => delivery.ConfirmDelivery();

        action.Should()
            .Throw<InvalidDeliveryStatusException>();
        delivery.Status.Should()
            .Be(initialStatus);
    }

    [Theory]
    [InlineData(DeliveryStatus.Pending)]
    [InlineData(DeliveryStatus.InTransit)]
    public void CancelDeliveryWithCorrectStatus(DeliveryStatus initialStatus)
    {
        var delivery = CreateDelivery(initialStatus);

        delivery.CancelDelivery();

        delivery.Status.Should()
            .Be(DeliveryStatus.Cancelled);
        delivery.FinishedAt.Should()
            .NotBeNull();
        delivery.FinishedAt.Value.Kind.Should()
            .Be(DateTimeKind.Utc);
    }

    [Theory]
    [InlineData(DeliveryStatus.Delivered)]
    [InlineData(DeliveryStatus.Cancelled)]
    public void CancelDeliveryWithIncorrectStatus(DeliveryStatus initialStatus)
    {
        var delivery = CreateDelivery(initialStatus);

        Action action = delivery.CancelDelivery;

        action.Should()
            .Throw<InvalidDeliveryStatusException>();
        delivery.Status.Should()
            .Be(initialStatus);
    }


    private Delivery CreateDelivery(DeliveryStatus status)
    {
        var deliveryId = Guid.NewGuid();
        var orderId = Guid.NewGuid();
        var delivery = new Delivery
        {
            DeliveryId = deliveryId,
            OrderId = orderId,
            CustomerName = "Test",
            CustomerEmail = "test@gmail.com",
            CreatedAt = DateTime.UtcNow,
        };

        switch (status)
        {
            case DeliveryStatus.Pending:
                break;
            case DeliveryStatus.InTransit:
                delivery.StartDelivery();
                break;
            case DeliveryStatus.Delivered:
                delivery.StartDelivery();
                delivery.ConfirmDelivery();
                break;
            case DeliveryStatus.Cancelled:
                delivery.CancelDelivery();
                break;
            default:
                throw new ArgumentOutOfRangeException();
        }

        return delivery;
    }
}
