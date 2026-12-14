using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Orders.Application.Orders.Models;
using Orders.Application.Orders.Services;
using Orders.Contracts.Deliveries;
using Orders.Contracts.Orders;
using Orders.Domain.Orders;
using Orders.Infrastructure.Persistence;

namespace OrderProject.IntegrationTests.Orders;

/// <summary>
/// Интеграционные тесты Orders: PostgreSQL, EF Core Outbox и сага OrderStateMachine.
/// </summary>
public class OrderSagaIntegrationTests : IClassFixture<OrdersIntegrationFixture>
{
    private readonly OrdersIntegrationFixture _fixture;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="OrderSagaIntegrationTests"/>.
    /// </summary>
    /// <param name="fixture">Фикстура с PostgreSQL и MassTransit TestHarness.</param>
    public OrderSagaIntegrationTests(OrdersIntegrationFixture fixture)
    {
        _fixture = fixture;
    }

    /// <summary>
    /// Проверяет сохранение заказа в PostgreSQL, доставку OrderCreated через Outbox и переход саги в Created.
    /// </summary>
    /// <returns>Задача выполнения теста.</returns>
    [Fact]
    public async Task CreateOrderSavingInPostgre()
    {
        var authorId = Guid.NewGuid();
        var request = new OrderUpsertModel
        {
            CustomerName = "Nura",
            CustomerEmail = "nura@gmail.com",
            TotalAmount = 150000,
        };

        var created = await CreateOrderAsync(request, authorId);

        var sagaId = await _fixture.WaitForSagaStateAsync(created.OrderId, m => m.Created);
        sagaId.Should()
            .NotBeNull();

        var orderInDb = await GetOrderFromDbAsync(created.OrderId);
        orderInDb.Should()
            .NotBeNull();
        orderInDb.AuthorId.Should()
            .Be(authorId);
        orderInDb.CustomerName.Should()
            .Be(request.CustomerName);
        orderInDb.CustomerEmail.Should()
            .Be(request.CustomerEmail);
        orderInDb.TotalAmount.Should()
            .Be(request.TotalAmount);
        orderInDb.Status.Should()
            .Be(OrderStatus.Created);
    }

    /// <summary>
    /// Проверяет обновление статуса саги и заказа в PostgreSQL по цепочке DeliveryStarted -> DeliveryCompleted.
    /// </summary>
    /// <returns>Задача выполнения теста.</returns>
    [Fact]
    public async Task DeliveryEventsUpdateSagaAndOrderStatus()
    {
        var created = await CreateOrderAsync();
        (await _fixture.WaitForSagaStateAsync(created.OrderId, m => m.Created))
            .Should()
            .NotBeNull();

        await _fixture.Harness.Bus.Publish(new DeliveryStarted { OrderId = created.OrderId });

        (await _fixture.WaitForSagaStateAsync(created.OrderId, m => m.InDelivery))
            .Should()
            .NotBeNull();

        var inDeliveryOrder = await GetOrderFromDbAsync(created.OrderId);
        inDeliveryOrder!.Status.Should()
            .Be(OrderStatus.InDelivery);

        await _fixture.Harness.Bus.Publish(new DeliveryCompleted { OrderId = created.OrderId });

        (await _fixture.WaitForSagaStateAsync(created.OrderId, m => m.Delivered))
            .Should()
            .NotBeNull();

        var deliveredOrder = await GetOrderFromDbAsync(created.OrderId);
        deliveredOrder!.Status.Should()
            .Be(OrderStatus.Delivered);
    }

    /// <summary>
    /// Проверяет немедленную отмену заказа в Created, публикацию OrderCancelled через Outbox и переход саги в Cancelled.
    /// </summary>
    /// <returns>Задача выполнения теста.</returns>
    [Fact]
    public async Task CancelOrderInCreatedStatusCancelsImmediatelyAndUpdatesSaga()
    {
        var created = await CreateOrderAsync();
        (await _fixture.WaitForSagaStateAsync(created.OrderId, m => m.Created))
            .Should()
            .NotBeNull();

        OrderCancelResult cancelResult;
        await using (var scope = _fixture.CreateScope())
        {
            var orderService = scope.ServiceProvider.GetRequiredService<IOrderService>();
            cancelResult = await orderService.CancelOrderByIdAsync(created.OrderId, CancellationToken.None);
        }

        cancelResult.Should()
            .Be(OrderCancelResult.Cancelled);

        (await _fixture.WaitForSagaStateAsync(created.OrderId, m => m.Cancelled))
            .Should()
            .NotBeNull();

        (await _fixture.ObservedEvents.WaitForAsync<OrderCancelled>(m => m.OrderId == created.OrderId))
            .Should()
            .BeTrue();

        var orderInDb = await GetOrderFromDbAsync(created.OrderId);
        orderInDb!.Status.Should()
            .Be(OrderStatus.Cancelled);
    }

    /// <summary>
    /// Проверяет двухфазную отмену заказа в InDelivery через сагу с успешным подтверждением DeliveryCancelled.
    /// </summary>
    /// <returns>Задача выполнения теста.</returns>
    [Fact]
    public async Task CancelOrderInDeliveryGoesThroughSagaAndCancelsWhenDeliveryCancelled()
    {
        var orderId = await CreateOrderInDeliveryAsync();

        OrderCancelResult cancelResult;
        await using (var scope = _fixture.CreateScope())
        {
            var orderService = scope.ServiceProvider.GetRequiredService<IOrderService>();
            cancelResult = await orderService.CancelOrderByIdAsync(orderId, CancellationToken.None);
        }

        cancelResult.Should()
            .Be(OrderCancelResult.CancellationRequested);

        (await _fixture.WaitForSagaStateAsync(orderId, m => m.CancellationRequested))
            .Should()
            .NotBeNull();

        (await _fixture.ObservedEvents.WaitForAsync<CancelDeliveryForOrder>(m => m.OrderId == orderId))
            .Should()
            .BeTrue();

        var pendingCancelOrder = await GetOrderFromDbAsync(orderId);
        pendingCancelOrder!.Status.Should()
            .Be(OrderStatus.CancellationRequested);

        await _fixture.Harness.Bus.Publish(new DeliveryCancelled { OrderId = orderId });

        (await _fixture.WaitForSagaStateAsync(orderId, m => m.Cancelled))
            .Should()
            .NotBeNull();

        var cancelledOrder = await GetOrderFromDbAsync(orderId);
        cancelledOrder!.Status.Should()
            .Be(OrderStatus.Cancelled);
    }

    /// <summary>
    /// Проверяет двухфазную отмену, когда курьер успел вручить заказ и прислал DeliveryCompleted.
    /// </summary>
    /// <returns>Задача выполнения теста.</returns>
    [Fact]
    public async Task CancelOrderInDeliveryResolvesToDeliveredWhenCourierCompletesDelivery()
    {
        var orderId = await CreateOrderInDeliveryAsync();

        await using (var scope = _fixture.CreateScope())
        {
            var orderService = scope.ServiceProvider.GetRequiredService<IOrderService>();
            var cancelResult = await orderService.CancelOrderByIdAsync(orderId, CancellationToken.None);
            cancelResult.Should()
                .Be(OrderCancelResult.CancellationRequested);
        }

        (await _fixture.WaitForSagaStateAsync(orderId, m => m.CancellationRequested))
            .Should()
            .NotBeNull();

        await _fixture.Harness.Bus.Publish(new DeliveryCompleted { OrderId = orderId });

        (await _fixture.WaitForSagaStateAsync(orderId, m => m.Delivered))
            .Should()
            .NotBeNull();

        var orderInDb = await GetOrderFromDbAsync(orderId);
        orderInDb!.Status.Should()
            .Be(OrderStatus.Delivered);
    }

    /// <summary>
    /// Проверяет компенсацию в саге при гонке, когда DeliveryCompleted обработан раньше OrderCancellationRequested.
    /// </summary>
    /// <returns>Задача выполнения теста.</returns>
    [Fact]
    public async Task OrderCancellationRequestedAfterDeliveredRestoresOrderStatusToDelivered()
    {
        var orderId = await CreateOrderInDeliveryAsync();

        await _fixture.Harness.Bus.Publish(new DeliveryCompleted { OrderId = orderId });
        (await _fixture.WaitForSagaStateAsync(orderId, m => m.Delivered))
            .Should()
            .NotBeNull();

        await using (var raceScope = _fixture.CreateScope())
        {
            var db = raceScope.ServiceProvider.GetRequiredService<OrderDbContext>();
            var order = await db.Orders.SingleAsync(o => o.OrderId == orderId);
            order.Status = OrderStatus.CancellationRequested;
            await db.SaveChangesAsync();
        }

        await _fixture.Harness.Bus.Publish(new OrderCancellationRequested { OrderId = orderId });

        var restored = await WaitForOrderStatusAsync(orderId, OrderStatus.Delivered);
        restored.Should()
            .BeTrue();

        (await _fixture.WaitForSagaStateAsync(orderId, m => m.Delivered))
            .Should()
            .NotBeNull();
    }

    /// <summary>
    /// Проверяет отмену заказа по таймауту начала доставки в состоянии Created.
    /// </summary>
    /// <returns>Задача выполнения теста.</returns>
    [Fact]
    public async Task DeliveryStartTimeoutInCreatedCancelsOrderAndPublishesOrderCancelled()
    {
        var created = await CreateOrderAsync();
        (await _fixture.WaitForSagaStateAsync(created.OrderId, m => m.Created))
            .Should()
            .NotBeNull();

        await _fixture.Harness.Bus.Publish(new OrderDeliveryStartTimeout { OrderId = created.OrderId });

        (await _fixture.WaitForSagaStateAsync(created.OrderId, m => m.Cancelled))
            .Should()
            .NotBeNull();

        (await _fixture.ObservedEvents.WaitForAsync<OrderCancelled>(m => m.OrderId == created.OrderId))
            .Should()
            .BeTrue();

        var orderInDb = await GetOrderFromDbAsync(created.OrderId);
        orderInDb!.Status.Should()
            .Be(OrderStatus.Cancelled);
    }

    /// <summary>
    /// Проверяет запрет обновления заказа в статусе CancellationRequested на реальной PostgreSQL.
    /// </summary>
    /// <returns>Задача выполнения теста.</returns>
    [Fact]
    public async Task UpdateOrderInCancellationRequestedStatusReturnsStatusConflict()
    {
        var orderId = await CreateOrderInDeliveryAsync();

        await using (var cancelScope = _fixture.CreateScope())
        {
            var orderService = cancelScope.ServiceProvider.GetRequiredService<IOrderService>();
            await orderService.CancelOrderByIdAsync(orderId, CancellationToken.None);
        }

        OrderUpdateResult updateResult;
        await using (var updateScope = _fixture.CreateScope())
        {
            var orderService = updateScope.ServiceProvider.GetRequiredService<IOrderService>();
            updateResult = await orderService.UpdateOrderAsync(
                orderId,
                new OrderUpsertModel
                {
                    CustomerName = "Updated Name",
                    CustomerEmail = "updated@mail.com",
                    TotalAmount = 99999,
                },
                CancellationToken.None);
        }

        updateResult.Outcome.Should()
            .Be(OrderUpdateOutcome.StatusConflict);
        updateResult.Order.Should()
            .BeNull();

        var orderInDb = await GetOrderFromDbAsync(orderId);
        orderInDb!.CustomerName.Should()
            .Be("Nura");
        orderInDb.Status.Should()
            .Be(OrderStatus.CancellationRequested);
    }

    private async Task<OrderViewModel> CreateOrderAsync(
        OrderUpsertModel? request = null,
        Guid? authorId = null)
    {
        await using var scope = _fixture.CreateScope();
        var orderService = scope.ServiceProvider.GetRequiredService<IOrderService>();

        return await orderService.CreateOrderAsync(
            request ?? new OrderUpsertModel
            {
                CustomerName = "Nura",
                CustomerEmail = "nura@gmail.com",
                TotalAmount = 150000,
            },
            authorId ?? Guid.NewGuid(),
            CancellationToken.None);
    }

    private async Task<Guid> CreateOrderInDeliveryAsync()
    {
        var created = await CreateOrderAsync();
        (await _fixture.WaitForSagaStateAsync(created.OrderId, m => m.Created))
            .Should()
            .NotBeNull();

        await _fixture.Harness.Bus.Publish(new DeliveryStarted { OrderId = created.OrderId });
        (await _fixture.WaitForSagaStateAsync(created.OrderId, m => m.InDelivery))
            .Should()
            .NotBeNull();

        return created.OrderId;
    }

    private async Task<Order?> GetOrderFromDbAsync(Guid orderId)
    {
        await using var scope = _fixture.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<OrderDbContext>();

        return await dbContext.Orders
            .AsNoTracking()
            .SingleOrDefaultAsync(o => o.OrderId == orderId);
    }

    private async Task<bool> WaitForOrderStatusAsync(Guid orderId, OrderStatus expectedStatus)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(10);

        while (DateTime.UtcNow < deadline)
        {
            var order = await GetOrderFromDbAsync(orderId);
            if (order is not null && order.Status == expectedStatus)
            {
                return true;
            }

            await Task.Delay(50);
        }

        return false;
    }
}
