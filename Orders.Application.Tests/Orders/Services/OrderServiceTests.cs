using Common.Abstractions;
using Common.Application.Pagination;
using FluentAssertions;
using FluentValidation;
using NSubstitute;
using Orders.Application.Orders.Models;
using Orders.Application.Orders.Repositories;
using Orders.Application.Orders.Services;
using Orders.Application.Orders.Validators;
using Orders.Contracts.Orders;
using Orders.Domain.Orders;

namespace Orders.Application.Tests.Orders.Services;

/// <summary>
/// Проверяет сценарии работы сервиса заказов.
/// </summary>
public class OrderServiceTests
{
    private readonly IOrderRepository _orderRepository;

    private readonly OrderService _orderService;

    private readonly IEventPublisher _eventPublisher;


    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="OrderServiceTests"/>.
    /// </summary>
    public OrderServiceTests()
    {
        _orderRepository = Substitute.For<IOrderRepository>();
        _eventPublisher = Substitute.For<IEventPublisher>();
        _orderService = new OrderService(
            repository: _orderRepository,
            validator: new OrderUpsertModelValidator(),
            paginationValidator: new PaginatedRequestValidator(),
            eventPublisher: _eventPublisher);
    }

    /// <summary>
    /// Проверка создания заказа и передачу его на сохранение.
    /// </summary>
    /// <returns>Задача выполнения проверки.</returns>
    [Fact]
    public async Task CreateOrderAsyncWithValidRequestAddsAndSavesOrder()
    {
        var authorId = Guid.NewGuid();
        var order = new OrderUpsertModel
        {
            CustomerName = "Test",
            CustomerEmail = "test@mail.com",
            TotalAmount = 15000,
        };


        var res = await _orderService.CreateOrderAsync(order, authorId, CancellationToken.None);

        res.CustomerName.Should()
            .Be(order.CustomerName);

        res.CustomerEmail.Should()
            .Be(order.CustomerEmail);

        res.TotalAmount.Should()
            .Be(order.TotalAmount);
        res.AuthorId.Should()
            .Be(authorId);

        await _orderRepository.Received(1).SaveChangesAsync(CancellationToken.None);

        res.OrderId.Should()
            .NotBe(Guid.Empty);

        _orderRepository.Received(1).Add(Arg.Is<Order>(o => o.OrderId == res.OrderId &&
                                                            o.CustomerName == order.CustomerName &&
                                                            o.CustomerEmail == order.CustomerEmail &&
                                                            o.TotalAmount == order.TotalAmount &&
                                                            o.AuthorId == authorId));

        await _eventPublisher.Received(1).PublishAsync(
            Arg.Is<OrderCreated>(m => m.OrderId == res.OrderId &&
                                      m.CustomerName == order.CustomerName &&
                                      m.CustomerEmail == order.CustomerEmail &&
                                      m.TotalAmount == order.TotalAmount &&
                                      m.CreatedAt == res.CreatedAt),
            CancellationToken.None);

        Received.InOrder(() =>
        {
            _eventPublisher.PublishAsync(Arg.Any<OrderCreated>(), CancellationToken.None);
            _orderRepository.SaveChangesAsync(CancellationToken.None);
        });
    }


    /// <summary>
    /// Проверяет, что невалидный заказ вызывает ошибку валидации без обращения к добавлению и сохранению.
    /// </summary>
    /// <returns>Задача выполнения проверки.</returns>
    [Fact]
    public async Task CreateOrderAsyncWithInvalidRequestDoesNotSaveOrder()
    {
        var authorId = Guid.NewGuid();
        var order = new OrderUpsertModel
        {
            CustomerName = "Test",
            CustomerEmail = "test@mail.com",
            TotalAmount = 0,
        };

        Func<Task> action = () => _orderService.CreateOrderAsync(order, authorId, CancellationToken.None);

        await action.Should()
            .ThrowAsync<ValidationException>();

        _orderRepository.DidNotReceive().Add(Arg.Any<Order>());
        await _orderRepository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());

        await _eventPublisher.DidNotReceive().PublishAsync(
            Arg.Any<OrderCreated>(), Arg.Any<CancellationToken>());
    }


    /// <summary>
    /// Проверяет результат отмены отсутствующего заказа.
    /// </summary>
    /// <returns>Задача выполнения проверки.</returns>
    [Fact]
    public async Task CancelMissingOrderReturnsNotFound()
    {
        var orderId = Guid.NewGuid();

        _orderRepository
            .GetByIdForUpdateAsync(orderId, CancellationToken.None)
            .Returns(Task.FromResult<Order?>(null));

        var res = await _orderService.CancelOrderByIdAsync(orderId, CancellationToken.None);

        res.Should()
            .Be(OrderCancelResult.NotFound);

        _orderRepository.DidNotReceive().Remove(Arg.Any<Order>());
        await _orderRepository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await _eventPublisher.DidNotReceive().PublishAsync(Arg.Any<OrderCancelled>(), Arg.Any<CancellationToken>());
    }


    /// <summary>
    /// Проверяет отмену заказа и повторный запрос на отмену.
    /// </summary>
    /// <param name="initialStatus">Состояние заказа перед первой отменой.</param>
    /// <returns>Задача выполнения проверки.</returns>
    [Theory]
    [InlineData(OrderStatus.Created)]
    public async Task CancelOrderTwiceSavesAndPublishesOnce(OrderStatus initialStatus)
    {
        var orderId = Guid.NewGuid();

        var order = new Order
        {
            OrderId = orderId,
            Status = initialStatus,
            CustomerName = "Test",
            CustomerEmail = "test@mail.com",
            CreatedAt = DateTime.UtcNow,
            TotalAmount = 15000,
        };

        _orderRepository
            .GetByIdForUpdateAsync(orderId, CancellationToken.None)
            .Returns(Task.FromResult<Order?>(order));

        var first = await _orderService.CancelOrderByIdAsync(orderId, CancellationToken.None);
        first.Should().Be(OrderCancelResult.Cancelled);
        order.Status.Should().Be(OrderStatus.Cancelled);

        var second = await _orderService.CancelOrderByIdAsync(orderId, CancellationToken.None);
        second.Should().Be(OrderCancelResult.Cancelled);

        _orderRepository.DidNotReceive().Remove(Arg.Any<Order>());
        await _eventPublisher.Received(1).PublishAsync(
            Arg.Is<OrderCancelled>(message => message.OrderId == orderId), CancellationToken.None);
        await _orderRepository.Received(1).SaveChangesAsync(CancellationToken.None);
        await _orderRepository.Received(1).CommitTransactionAsync(CancellationToken.None);
    }

    /// <summary>
    /// Проверяет отказ в отмене доставленного заказа.
    /// </summary>
    /// <returns>Задача выполнения проверки.</returns>
    [Fact]
    public async Task CancelDeliveredOrderReturnsAlreadyDelivered()
    {
        var order = new Order
        {
            OrderId = Guid.NewGuid(),
            CustomerName = "Test",
            CustomerEmail = "test@mail.com",
            Status = OrderStatus.Delivered,
        };
        _orderRepository.GetByIdForUpdateAsync(order.OrderId, CancellationToken.None).Returns(order);

        var result = await _orderService.CancelOrderByIdAsync(order.OrderId, CancellationToken.None);

        result
            .Should()
            .Be(OrderCancelResult.AlreadyDelivered);

        order
            .Status
            .Should()
            .Be(OrderStatus.Delivered);

        _orderRepository
            .DidNotReceive()
            .Remove(Arg.Any<Order>());

        await _orderRepository
            .DidNotReceive()
            .SaveChangesAsync(Arg.Any<CancellationToken>());
        await _eventPublisher
            .DidNotReceive()
            .PublishAsync(Arg.Any<OrderCancelled>(), Arg.Any<CancellationToken>());
    }


    /// <summary>
    /// Проверка обновления существующего заказа.
    /// </summary>
    /// <returns>Задача выполнения проверки.</returns>
    [Fact]
    public async Task UpdateExistingOrderAsyncAndSavesOrder()
    {
        var orderId = Guid.NewGuid();
        var authorId = Guid.NewGuid();
        var createdAt = DateTime.UtcNow;

        var orderToUpdate = new Order
        {
            OrderId = orderId,
            AuthorId = authorId,
            CustomerName = "Test",
            CustomerEmail = "test@mail.com",
            CreatedAt = createdAt,
            TotalAmount = 15000,
        };

        var request = new OrderUpsertModel
        {
            CustomerName = "Nura",
            CustomerEmail = "nura@mail.com",
            TotalAmount = 20000,
        };

        _orderRepository
            .GetByIdForUpdateAsync(orderId, CancellationToken.None)
            .Returns(Task.FromResult<Order?>(orderToUpdate));

        var res = await _orderService.UpdateOrderAsync(orderId, request, CancellationToken.None);

        res.Outcome.Should()
            .Be(OrderUpdateOutcome.Updated);

        res.Order.Should()
            .NotBeNull();

        res.Order.AuthorId.Should()
            .Be(authorId);
        res.Order.CustomerName.Should()
            .Be(request.CustomerName);
        res.Order.CustomerEmail.Should()
            .Be(request.CustomerEmail);
        res.Order.TotalAmount.Should()
            .Be(request.TotalAmount);

        res.Order.CreatedAt.Should()
            .Be(createdAt);
        res.Order.OrderId.Should()
            .Be(orderId);

        orderToUpdate.CustomerName.Should()
            .Be(request.CustomerName);
        orderToUpdate.CustomerEmail.Should()
            .Be(request.CustomerEmail);
        orderToUpdate.TotalAmount.Should()
            .Be(request.TotalAmount);

        orderToUpdate.CreatedAt.Should()
            .Be(createdAt);
        orderToUpdate.OrderId.Should()
            .Be(orderId);

        await _orderRepository.Received(1).BeginTransactionAsync(CancellationToken.None);
        await _orderRepository.Received(1).SaveChangesAsync(CancellationToken.None);
        await _orderRepository.Received(1).CommitTransactionAsync(CancellationToken.None);
        await _orderRepository.DidNotReceive().RollbackTransactionAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Проверяет, что обновление отсутствующего заказа возвращает null без сохранения изменений.
    /// </summary>
    /// <returns>Задача выполнения проверки.</returns>
    [Fact]
    public async Task UpdateNotExistingOrderAsync()
    {
        var orderId = Guid.NewGuid();

        var request = new OrderUpsertModel
        {
            CustomerName = "Nura",
            CustomerEmail = "nura@mail.com",
            TotalAmount = 20000,
        };

        _orderRepository
            .GetByIdForUpdateAsync(orderId, CancellationToken.None)
            .Returns(Task.FromResult<Order?>(null));

        var res = await _orderService.UpdateOrderAsync(orderId, request, CancellationToken.None);

        res.Outcome.Should()
            .Be(OrderUpdateOutcome.NotFound);
        res.Order.Should()
            .BeNull();

        await _orderRepository.Received(1).BeginTransactionAsync(CancellationToken.None);
        await _orderRepository.Received(1).RollbackTransactionAsync(CancellationToken.None);
        await _orderRepository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await _orderRepository.DidNotReceive().CommitTransactionAsync(Arg.Any<CancellationToken>());
        _orderRepository.DidNotReceive().Add(Arg.Any<Order>());
    }

    /// <summary>
    /// Проверяет, что невалидное обновление вызывает ошибку валидации без изменения заказа и сохранения.
    /// </summary>
    /// <returns>Задача выполнения проверки.</returns>
    [Fact]
    public async Task UpdateOrderAsyncWithNotValidRequestAndDoesNotChangeOrder()
    {
        var orderId = Guid.NewGuid();
        var createdAt = DateTime.UtcNow;

        var orderToUpdate = new Order
        {
            OrderId = orderId,
            CustomerName = "Test",
            CustomerEmail = "test@mail.com",
            CreatedAt = createdAt,
            TotalAmount = 15000,
        };

        var request = new OrderUpsertModel
        {
            CustomerName = "Nura",
            CustomerEmail = "nura@mail.com",
            TotalAmount = 0,
        };

        _orderRepository
            .GetByIdForUpdateAsync(orderId, CancellationToken.None)
            .Returns(Task.FromResult<Order?>(orderToUpdate));

        Func<Task> action = () => _orderService.UpdateOrderAsync(orderId, request, CancellationToken.None);

        await action.Should()
            .ThrowAsync<ValidationException>();

        orderToUpdate.CustomerName.Should()
            .Be("Test");
        orderToUpdate.CustomerEmail.Should()
            .Be("test@mail.com");
        orderToUpdate.TotalAmount.Should()
            .Be(15000);

        orderToUpdate.CreatedAt.Should()
            .Be(createdAt);
        orderToUpdate.OrderId.Should()
            .Be(orderId);

        await _orderRepository.DidNotReceive().BeginTransactionAsync(Arg.Any<CancellationToken>());
        await _orderRepository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }


    /// <summary>
    /// Проверка получения существующего заказа по id.
    /// </summary>
    /// <returns>Задача выполнения проверки.</returns>
    [Fact]
    public async Task GetExistingOrderByIdAsync()
    {
        var orderId = Guid.NewGuid();
        var authorId = Guid.NewGuid();
        var createdAt = DateTime.UtcNow;
        var order = new Order
        {
            OrderId = orderId,
            AuthorId = authorId,
            CustomerName = "Test",
            CustomerEmail = "test@mail.com",
            CreatedAt = createdAt,
            TotalAmount = 15000,
        };

        _orderRepository
            .GetByIdAsync(orderId, CancellationToken.None)
            .Returns(Task.FromResult<Order?>(order));

        var res = await _orderService.GetOrderByIdAsync(orderId, CancellationToken.None);

        res.Should()
            .NotBeNull();

        res.AuthorId.Should()
            .Be(authorId);
        res.CustomerName.Should()
            .Be(order.CustomerName);
        res.CustomerEmail.Should()
            .Be(order.CustomerEmail);
        res.TotalAmount.Should()
            .Be(order.TotalAmount);

        res.CreatedAt.Should()
            .Be(createdAt);
        res.OrderId.Should()
            .Be(orderId);
    }


    /// <summary>
    /// Проверяет, что получение отсутствующего заказа возвращает null.
    /// </summary>
    /// <returns>Задача выполнения проверки.</returns>
    [Fact]
    public async Task GetNotExistingOrderByIdAsync()
    {
        var orderId = Guid.NewGuid();

        _orderRepository
            .GetByIdAsync(orderId, CancellationToken.None)
            .Returns(Task.FromResult<Order?>(null));

        var res = await _orderService.GetOrderByIdAsync(orderId, CancellationToken.None);

        res.Should()
            .BeNull();
    }

    /// <summary>
    /// Проверка получения всех заказов с валидной пагинацией.
    /// </summary>
    /// <returns>Задача выполнения проверки.</returns>
    [Fact]
    public async Task GetAllAsyncWithValidRequest()
    {
        var request = new PaginatedRequest
        {
            Page = 2,
            PageSize = 1,
        };

        var expectedPage = new PaginatedResult<OrderViewModel>
        {
            Page = 2,
            PageSize = 1,
            TotalCount = 3,
            Items = new List<OrderViewModel>
            {
                new OrderViewModel
                {
                    CustomerName = "Test",
                    CustomerEmail = "test@mail.com",
                    CreatedAt = DateTime.UtcNow,
                    TotalAmount = 15000,
                },
            },
        };

        _orderRepository.GetAllAsync(request, CancellationToken.None)
            .Returns(Task.FromResult<PaginatedResult<OrderViewModel>>(expectedPage));

        var result = await _orderService.GetAllAsync(request, CancellationToken.None);

        result.Should()
            .BeEquivalentTo(expectedPage);

        await _orderRepository.Received(1).GetAllAsync(Arg.Is<PaginatedRequest>(request), CancellationToken.None);
    }

    /// <summary>
    /// Проверка получения всех заказов с невалидной пагинацией.
    /// </summary>
    /// <returns>Задача выполнения проверки.</returns>
    [Fact]
    public async Task GetAllAsyncWithNotValidRequestAndThrowsException()
    {
        var request = new PaginatedRequest
        {
            Page = 0,
            PageSize = 10,
        };


        Func<Task> action = () => _orderService.GetAllAsync(request, CancellationToken.None);

        await action.Should()
            .ThrowAsync<ValidationException>();

        await _orderRepository.DidNotReceive().GetAllAsync(Arg.Any<PaginatedRequest>(), Arg.Any<CancellationToken>());
    }


    [Theory]
    [InlineData(OrderStatus.Delivered)]
    [InlineData(OrderStatus.Cancelled)]
    [InlineData(OrderStatus.CancellationRequested)]
    public async Task UpdateDeliveredOrCancelledOrderReturnsConflict(OrderStatus initialStatus)
    {
        var orderId = Guid.NewGuid();
        var authorId = Guid.NewGuid();
        var createdAt = DateTime.Now;
        var order = new Order
        {
            OrderId = orderId,
            AuthorId = authorId,
            CustomerName = "Test",
            CustomerEmail = "test@mail.com",
            CreatedAt = createdAt,
            TotalAmount = 15000,
            Status = initialStatus,
        };

        _orderRepository.GetByIdForUpdateAsync(orderId, CancellationToken.None)
            .Returns(Task.FromResult<Order?>(order));

        var request = new OrderUpsertModel
        {
            CustomerName = "Nura",
            CustomerEmail = "nura@mail.com",
            TotalAmount = 1123321,
        };

        var res = await _orderService.UpdateOrderAsync(orderId, request, CancellationToken.None);

        res.Outcome.Should()
            .Be(OrderUpdateOutcome.StatusConflict);
        res.Order.Should()
            .BeNull();

        order.CustomerName.Should()
            .Be("Test");
        order.CustomerEmail.Should()
            .Be("test@mail.com");
        order.TotalAmount.Should()
            .Be(15000);

        await _orderRepository.Received(1).BeginTransactionAsync(CancellationToken.None);
        await _orderRepository.Received(1).RollbackTransactionAsync(CancellationToken.None);
        await _orderRepository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await _orderRepository.DidNotReceive().CommitTransactionAsync(Arg.Any<CancellationToken>());
    }


    /// <summary>
    ///
    /// </summary>
    /// <param name="initialStatus"></param>
    [Theory]
    [InlineData(OrderStatus.InDelivery)]
    [InlineData(OrderStatus.Delivered)]
    [InlineData(OrderStatus.Cancelled)]
    public async Task ApplyDeliveryStatus(OrderStatus initialStatus)
    {
        var orderId = Guid.NewGuid();
        await _orderService.ApplyDeliveryStatusAsync(orderId, initialStatus, CancellationToken.None);
        await _orderRepository.Received(1).ApplyDeliveryStatusAsync(orderId, initialStatus, CancellationToken.None);
    }


    /// <summary>
    ///
    /// </summary>
    [Fact]
    public async Task ApplyDeliveryThrowsException()
    {
        var orderId = Guid.NewGuid();
        Func<Task> action = () => _orderService.ApplyDeliveryStatusAsync(orderId, OrderStatus.Created, CancellationToken.None);

        await action.Should()
            .ThrowAsync<ArgumentOutOfRangeException>();

        await _orderRepository.DidNotReceive()
            .ApplyDeliveryStatusAsync(Arg.Any<Guid>(), Arg.Any<OrderStatus>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Проверяет запрос отмены заказа в доставке и идемпотентность повторного запроса.
    /// </summary>
    /// <returns>Задача выполнения проверки.</returns>
    [Fact]
    public async Task CancelInDeliveryOrderRequestsCancellationAndPublishesOnce()
    {
        var orderId = Guid.NewGuid();
        var order = new Order
        {
            OrderId = orderId,
            Status = OrderStatus.InDelivery,
            CustomerName = "Test",
            CustomerEmail = "test@mail.com",
            CreatedAt = DateTime.UtcNow,
            TotalAmount = 15000,
        };

        _orderRepository
            .GetByIdForUpdateAsync(orderId, CancellationToken.None)
            .Returns(Task.FromResult<Order?>(order));

        var first = await _orderService.CancelOrderByIdAsync(orderId, CancellationToken.None);
        first.Should().Be(OrderCancelResult.CancellationRequested);
        order.Status.Should().Be(OrderStatus.CancellationRequested);

        var second = await _orderService.CancelOrderByIdAsync(orderId, CancellationToken.None);
        second.Should().Be(OrderCancelResult.CancellationRequested);

        await _eventPublisher.Received(1).PublishAsync(
            Arg.Is<OrderCancellationRequested>(message => message.OrderId == orderId),
            CancellationToken.None);
        await _eventPublisher.DidNotReceive().PublishAsync(
            Arg.Any<OrderCancelled>(),
            Arg.Any<CancellationToken>());
        await _orderRepository.Received(1).SaveChangesAsync(CancellationToken.None);
        await _orderRepository.Received(1).CommitTransactionAsync(CancellationToken.None);
        await _orderRepository.Received(1).RollbackTransactionAsync(CancellationToken.None);
    }
}
