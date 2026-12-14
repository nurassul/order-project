using Deliveries.Application.Deliveries.Services;
using Deliveries.Domain.Models;
using Deliveries.Domain.Models.Enums;
using Deliveries.Infrastructure.Persistance;
using FluentAssertions;
using MassTransit;
using MassTransit.EntityFrameworkCoreIntegration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Orders.Contracts.Deliveries;
using Orders.Contracts.Orders;

namespace OrderProject.IntegrationTests.Deliveries;

/// <summary>
/// Интеграционные тесты Deliveries: PostgreSQL, консьюмеры, блокировки и EF Core Outbox/Inbox.
/// </summary>
public class DeliveriesIntegrationTests : IClassFixture<DeliveriesIntegrationFixture>
{
    private readonly DeliveriesIntegrationFixture _fixture;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="DeliveriesIntegrationTests"/>.
    /// </summary>
    /// <param name="fixture">Фикстура с PostgreSQL и MassTransit TestHarness.</param>
    public DeliveriesIntegrationTests(DeliveriesIntegrationFixture fixture)
    {
        _fixture = fixture;
    }

    /// <summary>
    /// Проверяет создание доставки по OrderCreated и отсутствие дублей при повторном событии для того же OrderId.
    /// </summary>
    /// <returns>Задача выполнения теста.</returns>
    [Fact]
    public async Task OrderCreatedConsumerCreatesDeliveryOnceAndIgnoresDuplicateOrderId()
    {
        var orderId = Guid.NewGuid();
        var firstMessageId = Guid.NewGuid();

        await _fixture.Harness.Bus.Publish(
            new OrderCreated
            {
                OrderId = orderId,
                CustomerName = "Nura",
                CustomerEmail = "nura@mail.com",
                TotalAmount = 15000,
                CreatedAt = DateTime.UtcNow,
            },
            ctx => ctx.MessageId = firstMessageId);

        (await WaitForInboxConsumedAsync(firstMessageId))
            .Should()
            .BeTrue();

        var firstDelivery = await GetDeliveryByOrderIdAsync(orderId);
        firstDelivery.Should()
            .NotBeNull();
        firstDelivery.Status.Should()
            .Be(DeliveryStatus.Pending);

        var secondMessageId = Guid.NewGuid();
        await _fixture.Harness.Bus.Publish(
            new OrderCreated
            {
                OrderId = orderId,
                CustomerName = "Nura",
                CustomerEmail = "nura@mail.com",
                TotalAmount = 15000,
                CreatedAt = DateTime.UtcNow,
            },
            ctx => ctx.MessageId = secondMessageId);

        (await WaitForInboxConsumedAsync(secondMessageId))
            .Should()
            .BeTrue();

        await using var scope = _fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DeliveryDbContext>();
        var count = await db.Deliveries.CountAsync(d => d.OrderId == orderId);
        count.Should()
            .Be(1);
    }

    /// <summary>
    /// Проверяет гонку: OrderCancelled пришёл раньше OrderCreated, отмена запоминается и доставка не создаётся.
    /// </summary>
    /// <returns>Задача выполнения теста.</returns>
    [Fact]
    public async Task OrderCancelledBeforeOrderCreatedRemembersCancellationAndSkipsDeliveryCreation()
    {
        var orderId = Guid.NewGuid();
        var cancelMessageId = Guid.NewGuid();
        var createMessageId = Guid.NewGuid();

        await _fixture.Harness.Bus.Publish(
            new OrderCancelled { OrderId = orderId },
            ctx => ctx.MessageId = cancelMessageId);

        (await WaitForInboxConsumedAsync(cancelMessageId))
            .Should()
            .BeTrue();

        await _fixture.Harness.Bus.Publish(
            new OrderCreated
            {
                OrderId = orderId,
                CustomerName = "Nura",
                CustomerEmail = "nura@mail.com",
                TotalAmount = 15000,
                CreatedAt = DateTime.UtcNow,
            },
            ctx => ctx.MessageId = createMessageId);

        (await WaitForInboxConsumedAsync(createMessageId))
            .Should()
            .BeTrue();

        var delivery = await GetDeliveryByOrderIdAsync(orderId);
        delivery.Should()
            .BeNull();

        await using var scope = _fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DeliveryDbContext>();
        var remembered = await db.Set<CancelledDeliveryOrder>()
            .AsNoTracking()
            .AnyAsync(x => x.OrderId == orderId);
        remembered.Should()
            .BeTrue();
    }

    /// <summary>
    /// Проверяет обработку команды CancelDeliveryForOrder от саги: отменяет доставку в InTransit и публикует DeliveryCancelled.
    /// </summary>
    /// <returns>Задача выполнения теста.</returns>
    [Fact]
    public async Task CancelDeliveryForOrderCancelsInTransitDeliveryAndPublishesDeliveryCancelled()
    {
        var delivery = await CreateDeliveryViaEventAsync();

        await using (var startScope = _fixture.CreateScope())
        {
            var deliveryService = startScope.ServiceProvider.GetRequiredService<IDeliveryService>();
            var started = await deliveryService.StartDelivery(delivery.DeliveryId, CancellationToken.None);
            started!.Status.Should()
                .Be(DeliveryStatus.InTransit);
        }

        (await _fixture.ObservedEvents.WaitForAsync<DeliveryStarted>(m => m.OrderId == delivery.OrderId))
            .Should()
            .BeTrue();

        var cancelRequestId = Guid.NewGuid();
        await _fixture.Harness.Bus.Publish(
            new CancelDeliveryForOrder { OrderId = delivery.OrderId },
            ctx => ctx.MessageId = cancelRequestId);

        (await WaitForInboxConsumedAsync(cancelRequestId))
            .Should()
            .BeTrue();

        (await _fixture.ObservedEvents.WaitForAsync<DeliveryCancelled>(m => m.OrderId == delivery.OrderId))
            .Should()
            .BeTrue();

        var updated = await GetDeliveryByOrderIdAsync(delivery.OrderId);
        updated!.Status.Should()
            .Be(DeliveryStatus.Cancelled);
        updated.FinishedAt.Should()
            .NotBeNull();
    }

    /// <summary>
    /// Проверяет обработку CancelDeliveryForOrder для уже доставленного заказа: статус остаётся Delivered и публикуется DeliveryCompleted.
    /// </summary>
    /// <returns>Задача выполнения теста.</returns>
    [Fact]
    public async Task CancelDeliveryForOrderOnDeliveredDeliveryPublishesDeliveryCompleted()
    {
        var delivery = await CreateDeliveryViaEventAsync();

        await using (var startScope = _fixture.CreateScope())
        {
            var deliveryService = startScope.ServiceProvider.GetRequiredService<IDeliveryService>();
            await deliveryService.StartDelivery(delivery.DeliveryId, CancellationToken.None);
        }

        await using (var confirmScope = _fixture.CreateScope())
        {
            var deliveryService = confirmScope.ServiceProvider.GetRequiredService<IDeliveryService>();
            var confirmed = await deliveryService.ConfirmDelivery(delivery.DeliveryId, CancellationToken.None);
            confirmed!.Status.Should()
                .Be(DeliveryStatus.Delivered);
        }

        (await _fixture.ObservedEvents.WaitForAsync<DeliveryCompleted>(m => m.OrderId == delivery.OrderId))
            .Should()
            .BeTrue();

        var cancelRequestId = Guid.NewGuid();
        await _fixture.Harness.Bus.Publish(
            new CancelDeliveryForOrder { OrderId = delivery.OrderId },
            ctx => ctx.MessageId = cancelRequestId);

        (await WaitForInboxConsumedAsync(cancelRequestId))
            .Should()
            .BeTrue();

        (await _fixture.ObservedEvents.WaitForCountAsync<DeliveryCompleted>(
                m => m.OrderId == delivery.OrderId,
                expectedCount: 2))
            .Should()
            .BeTrue();

        _fixture.ObservedEvents.Has<DeliveryCancelled>(m => m.OrderId == delivery.OrderId)
            .Should()
            .BeFalse();

        var updated = await GetDeliveryByOrderIdAsync(delivery.OrderId);
        updated!.Status.Should()
            .Be(DeliveryStatus.Delivered);
    }

    /// <summary>
    /// Проверяет обработку CancelDeliveryForOrder, если доставка ещё не создана: отмена запоминается и публикуется DeliveryCancelled.
    /// </summary>
    /// <returns>Задача выполнения теста.</returns>
    [Fact]
    public async Task CancelDeliveryForOrderWhenDeliveryMissingRemembersCancellationAndPublishesDeliveryCancelled()
    {
        var orderId = Guid.NewGuid();
        var cancelRequestId = Guid.NewGuid();

        await _fixture.Harness.Bus.Publish(
            new CancelDeliveryForOrder { OrderId = orderId },
            ctx => ctx.MessageId = cancelRequestId);

        (await WaitForInboxConsumedAsync(cancelRequestId))
            .Should()
            .BeTrue();

        (await _fixture.ObservedEvents.WaitForAsync<DeliveryCancelled>(m => m.OrderId == orderId))
            .Should()
            .BeTrue();

        await using var scope = _fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DeliveryDbContext>();
        var remembered = await db.Set<CancelledDeliveryOrder>()
            .AsNoTracking()
            .AnyAsync(x => x.OrderId == orderId);
        remembered.Should()
            .BeTrue();
    }

    private async Task<Delivery> CreateDeliveryViaEventAsync()
    {
        var orderId = Guid.NewGuid();
        var messageId = Guid.NewGuid();

        await _fixture.Harness.Bus.Publish(
            new OrderCreated
            {
                OrderId = orderId,
                CustomerName = "Nura",
                CustomerEmail = "nura@mail.com",
                TotalAmount = 15000,
                CreatedAt = DateTime.UtcNow,
            },
            ctx => ctx.MessageId = messageId);

        (await WaitForInboxConsumedAsync(messageId))
            .Should()
            .BeTrue();

        var delivery = await GetDeliveryByOrderIdAsync(orderId);
        delivery.Should()
            .NotBeNull();

        return delivery;
    }

    private async Task<Delivery?> GetDeliveryByOrderIdAsync(Guid orderId)
    {
        await using var scope = _fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DeliveryDbContext>();

        return await db.Deliveries
            .AsNoTracking()
            .SingleOrDefaultAsync(d => d.OrderId == orderId);
    }

    private Task<bool> WaitForInboxConsumedAsync(Guid messageId)
    {
        return DeliveriesIntegrationFixture.WaitUntilAsync(async () =>
        {
            await using var scope = _fixture.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<DeliveryDbContext>();

            return await db.Set<InboxState>()
                .AsNoTracking()
                .AnyAsync(x => x.MessageId == messageId && x.Consumed != null);
        });
    }
}
