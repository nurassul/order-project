using Common.Abstractions;
using Deliveries.Domain.Models;
using Common.Application.Pagination;
using Deliveries.Application.Deliveries.Models;
using Deliveries.Application.Deliveries.Repositories;
using Deliveries.Application.Deliveries.Services;
using Deliveries.Domain.Exceptions;
using Deliveries.Domain.Models.Enums;
using FluentAssertions;
using FluentValidation;
using NSubstitute;
using Orders.Contracts.Deliveries;

namespace Deliveries.Application.Tests.Deliveries.Services;

/// <summary>
/// Проверяет сценарий работы сервиса доставок.
/// </summary>
public class DeliveryServiceTests
{
    private readonly IDeliveryRepository _deliveryRepository;

    private readonly DeliveryService _deliveryService;

    private readonly IEventPublisher _eventPublisher;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="DeliveryServiceTests"/>.
    /// </summary>
    public DeliveryServiceTests()
    {
        _deliveryRepository = Substitute.For<IDeliveryRepository>();
        _eventPublisher = Substitute.For<IEventPublisher>();
        _deliveryService = new DeliveryService(
            deliveryRepository: _deliveryRepository,
            paginatedRequestValidator: new PaginatedRequestValidator(),
            eventPublisher: _eventPublisher);
    }

    /// <summary>
    /// Проверка создания новой доставки.
    /// </summary>
    /// <returns>Задача выполнения проверки.</returns>
    [Fact]
    public async Task CreateForOrderAsyncWithNewOrderCreatesDelivery()
    {
        var orderId = Guid.NewGuid();
        var customerName = "Test";
        var customerEmail = "test@mail.com";

        _deliveryRepository.ExistByOrderIdAsync(orderId, CancellationToken.None)
            .Returns(false);

        var res = await _deliveryService.CreateForOrderAsync(
            orderId,
            customerName,
            customerEmail,
            CancellationToken.None);

        res.Should()
            .NotBeNull();
        res.Should()
            .NotBe(Guid.Empty);

        _deliveryRepository.Received(1).Add(
            Arg.Is<Delivery>(delivery =>
                delivery.OrderId == orderId &&
                delivery.CustomerName == customerName &&
                delivery.CustomerEmail == customerEmail &&
                delivery.DeliveryId == res &&
                delivery.Status == DeliveryStatus.Pending));

        await _deliveryRepository.Received(1).SaveChangesAsync(CancellationToken.None);
    }


    /// <summary>
    /// Проверяет повторное создание доставки для того же заказа.
    /// </summary>
    /// <returns>Задача выполнения проверки.</returns>
    [Fact]
    public async Task CreateForOrderAsyncWithExistsDelivery()
    {
        var orderId = Guid.NewGuid();
        var customerName = "Test";
        var customerEmail = "test@mail.com";

        _deliveryRepository.ExistByOrderIdAsync(orderId, CancellationToken.None)
            .Returns(true);

        var res = await _deliveryService.CreateForOrderAsync(
            orderId,
            customerName,
            customerEmail,
            CancellationToken.None);

        res.Should()
            .BeNull();

        _deliveryRepository.DidNotReceive().Add(Arg.Any<Delivery>());
        await _deliveryRepository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Проверяет получение существующей доставки.
    /// </summary>
    /// <returns>Задача выполнения проверки.</returns>
    [Fact]
    public async Task GetExistingDeliveryByIdAsync()
    {
        var deliveryId = Guid.NewGuid();
        var orderId = Guid.NewGuid();
        var createdAt = DateTime.UtcNow;
        var delivery = new Delivery
        {
            DeliveryId = deliveryId,
            OrderId = orderId,
            CustomerName = "Test",
            CustomerEmail = "test@mail.com",
            CreatedAt = createdAt,
        };

        _deliveryRepository.GetByIdAsync(deliveryId, CancellationToken.None)
            .Returns(delivery);

        var res = await _deliveryService.GetByIdAsync(deliveryId, CancellationToken.None);

        res.Should()
            .NotBeNull();

        res.DeliveryId.Should()
            .Be(deliveryId);
        res.OrderId.Should()
            .Be(orderId);
        res.CustomerName.Should()
            .Be("Test");
        res.CustomerEmail.Should()
            .Be("test@mail.com");
        res.Status.Should()
            .Be(DeliveryStatus.Pending);
        res.CreatedAt.Should()
            .Be(createdAt);
    }

    /// <summary>
    /// Проверяет получение отсутствующей доставки.
    /// </summary>
    /// <returns>Задача выполнения проверки.</returns>
    [Fact]
    public async Task GetNotExistingDeliveryReturnsNull()
    {
        var deliveryId = Guid.NewGuid();

        _deliveryRepository.GetByIdAsync(deliveryId, CancellationToken.None)
            .Returns((Delivery?)null);

        var res = await _deliveryService.GetByIdAsync(deliveryId, CancellationToken.None);

        res.Should()
            .BeNull();

        await _deliveryRepository.Received(1)
            .GetByIdAsync(deliveryId, CancellationToken.None);
    }


    /// <summary>
    /// Проверка получения доставок с валидным запросом.
    /// </summary>
    /// <returns>Задача выполнения проверки.</returns>
    [Fact]
    public async Task GetAllAsyncWithValidRequest()
    {
        var request = new PaginatedRequest
        {
            Page = 2,
            PageSize = 2,
        };

        var expectedPage = new PaginatedResult<DeliveryViewModel>
        {
            Page = 2,
            PageSize = 2,
            TotalCount = 3,
            Items = new List<DeliveryViewModel>
            {
                new DeliveryViewModel
                {
                    CustomerName = "Test",
                    CustomerEmail = "test@mail.com",
                    Status = DeliveryStatus.Pending,
                    CreatedAt = DateTime.UtcNow,
                },
            },
        };

        _deliveryRepository.GetAllAsync(request, CancellationToken.None)
            .Returns(Task.FromResult<PaginatedResult<DeliveryViewModel>>(expectedPage));

        var result = await _deliveryService.GetAllAsync(request, CancellationToken.None);

        result.Should()
            .BeSameAs(expectedPage);

        await _deliveryRepository.Received(1)
            .GetAllAsync(request, CancellationToken.None);
    }

    /// <summary>
    /// Проверка получения всех доставок с невалидной пагинацией.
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


        Func<Task> action = () => _deliveryService.GetAllAsync(request, CancellationToken.None);

        await action.Should()
            .ThrowAsync<ValidationException>();

        await _deliveryRepository.DidNotReceive()
            .GetAllAsync(Arg.Any<PaginatedRequest>(), Arg.Any<CancellationToken>());
    }


    /// <summary>
    /// Проверяет успешный перевод доставки из Pending в InTransit и публикацию события.
    /// </summary>
    /// <returns>Задача выполнения проверки.</returns>
    [Fact]
    public async Task SuccessfulStartDelivery()
    {
        var delivery = CreateDelivery(DeliveryStatus.Pending);

        _deliveryRepository.GetByIdForUpdateAsync(delivery.DeliveryId, CancellationToken.None)
            .Returns(delivery);

        var res = await _deliveryService.StartDelivery(delivery.DeliveryId, CancellationToken.None);

        res.Should()
            .NotBeNull();
        res.Status.Should()
            .Be(DeliveryStatus.InTransit);
        res.DeliveryId.Should()
            .Be(delivery.DeliveryId);
        res.OrderId.Should()
            .Be(delivery.OrderId);

        Received.InOrder(() =>
        {
            _deliveryRepository.BeginTransactionAsync(CancellationToken.None);
            _eventPublisher.PublishAsync(
                Arg.Is<DeliveryStarted>(m => m.OrderId == delivery.OrderId),
                CancellationToken.None);
            _deliveryRepository.SaveChangesAsync(CancellationToken.None);
            _deliveryRepository.CommitTransactionAsync(CancellationToken.None);
        });

        await _deliveryRepository.DidNotReceive()
            .RollbackTransactionAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Проверяет возврат null и откат транзакции при старте отсутствующей доставки.
    /// </summary>
    /// <returns>Задача выполнения проверки.</returns>
    [Fact]
    public async Task StartDeliveryThatDontExist()
    {
        var deliveryId = Guid.NewGuid();

        _deliveryRepository.GetByIdForUpdateAsync(deliveryId, CancellationToken.None)
            .Returns(Task.FromResult<Delivery?>(null));

        var res = await _deliveryService.StartDelivery(deliveryId, CancellationToken.None);

        res.Should()
            .BeNull();

        await _deliveryRepository.Received(1).BeginTransactionAsync(CancellationToken.None);
        await _deliveryRepository.Received(1).RollbackTransactionAsync(CancellationToken.None);
        await _eventPublisher.DidNotReceive().PublishAsync(Arg.Any<DeliveryStarted>(), Arg.Any<CancellationToken>());
        await _deliveryRepository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await _deliveryRepository.DidNotReceive().CommitTransactionAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Проверяет отказ в старте доставки из неподходящего статуса и откат транзакции.
    /// </summary>
    /// <param name="initialStatus">Начальный статус доставки.</param>
    /// <returns>Задача выполнения проверки.</returns>
    [Theory]
    [InlineData(DeliveryStatus.InTransit)]
    [InlineData(DeliveryStatus.Delivered)]
    [InlineData(DeliveryStatus.Cancelled)]
    public async Task StartDeliveryWithIncorrectStatus(DeliveryStatus initialStatus)
    {
        var delivery = CreateDelivery(initialStatus);

        _deliveryRepository.GetByIdForUpdateAsync(delivery.DeliveryId, CancellationToken.None)
            .Returns(delivery);

        Func<Task> action = () => _deliveryService.StartDelivery(delivery.DeliveryId, CancellationToken.None);
        await action.Should()
            .ThrowAsync<InvalidDeliveryStatusException>();

        await _deliveryRepository.Received(1).BeginTransactionAsync(CancellationToken.None);
        await _deliveryRepository.Received(1).RollbackTransactionAsync(CancellationToken.None);
        await _eventPublisher.DidNotReceive().PublishAsync(Arg.Any<DeliveryStarted>(), Arg.Any<CancellationToken>());
        await _deliveryRepository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await _deliveryRepository.DidNotReceive().CommitTransactionAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Проверяет успешное подтверждение доставки из InTransit в Delivered и публикацию события.
    /// </summary>
    /// <returns>Задача выполнения проверки.</returns>
    [Fact]
    public async Task SuccessfulConfirmDelivery()
    {
        var delivery = CreateDelivery(DeliveryStatus.InTransit);

        _deliveryRepository.GetByIdForUpdateAsync(delivery.DeliveryId, CancellationToken.None)
            .Returns(delivery);

        var res = await _deliveryService.ConfirmDelivery(delivery.DeliveryId, CancellationToken.None);

        res.Should()
            .NotBeNull();
        res.Status.Should()
            .Be(DeliveryStatus.Delivered);
        res.DeliveryId.Should()
            .Be(delivery.DeliveryId);
        res.OrderId.Should()
            .Be(delivery.OrderId);

        Received.InOrder(() =>
        {
            _deliveryRepository.BeginTransactionAsync(CancellationToken.None);
            _eventPublisher.PublishAsync(
                Arg.Is<DeliveryCompleted>(m => m.OrderId == delivery.OrderId),
                CancellationToken.None);
            _deliveryRepository.SaveChangesAsync(CancellationToken.None);
            _deliveryRepository.CommitTransactionAsync(CancellationToken.None);
        });

        await _deliveryRepository.DidNotReceive()
            .RollbackTransactionAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Проверяет возврат null и откат транзакции при подтверждении отсутствующей доставки.
    /// </summary>
    /// <returns>Задача выполнения проверки.</returns>
    [Fact]
    public async Task ConfirmDeliveryThatDontExist()
    {
        var deliveryId = Guid.NewGuid();

        _deliveryRepository.GetByIdForUpdateAsync(deliveryId, CancellationToken.None)
            .Returns(Task.FromResult<Delivery?>(null));

        var res = await _deliveryService.ConfirmDelivery(deliveryId, CancellationToken.None);

        res.Should()
            .BeNull();

        await _deliveryRepository.Received(1).BeginTransactionAsync(CancellationToken.None);
        await _deliveryRepository.Received(1).RollbackTransactionAsync(CancellationToken.None);
        await _eventPublisher.DidNotReceive().PublishAsync(Arg.Any<DeliveryCompleted>(), Arg.Any<CancellationToken>());
        await _deliveryRepository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await _deliveryRepository.DidNotReceive().CommitTransactionAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Проверяет отказ в подтверждении доставки из неподходящего статуса и откат транзакции.
    /// </summary>
    /// <param name="initialStatus">Начальный статус доставки.</param>
    /// <returns>Задача выполнения проверки.</returns>
    [Theory]
    [InlineData(DeliveryStatus.Pending)]
    [InlineData(DeliveryStatus.Delivered)]
    [InlineData(DeliveryStatus.Cancelled)]
    public async Task ConfirmDeliveryWithIncorrectStatus(DeliveryStatus initialStatus)
    {
        var delivery = CreateDelivery(initialStatus);

        _deliveryRepository.GetByIdForUpdateAsync(delivery.DeliveryId, CancellationToken.None)
            .Returns(delivery);

        Func<Task> action = () => _deliveryService.ConfirmDelivery(delivery.DeliveryId, CancellationToken.None);
        await action.Should()
            .ThrowAsync<InvalidDeliveryStatusException>();

        await _deliveryRepository.Received(1).BeginTransactionAsync(CancellationToken.None);
        await _deliveryRepository.Received(1).RollbackTransactionAsync(CancellationToken.None);
        await _eventPublisher.DidNotReceive().PublishAsync(Arg.Any<DeliveryCompleted>(), Arg.Any<CancellationToken>());
        await _deliveryRepository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await _deliveryRepository.DidNotReceive().CommitTransactionAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Проверяет успешную отмену доставки из Pending или InTransit и публикацию события.
    /// </summary>
    /// <param name="initialStatus">Начальный статус доставки.</param>
    /// <returns>Задача выполнения проверки.</returns>
    [Theory]
    [InlineData(DeliveryStatus.Pending)]
    [InlineData(DeliveryStatus.InTransit)]
    public async Task SuccessfulCancelDelivery(DeliveryStatus initialStatus)
    {
        var delivery = CreateDelivery(initialStatus);

        _deliveryRepository.GetByIdForUpdateAsync(delivery.DeliveryId, CancellationToken.None)
            .Returns(delivery);

        var res = await _deliveryService.CancelDelivery(delivery.DeliveryId, CancellationToken.None);

        res.Should()
            .NotBeNull();
        res.Status.Should()
            .Be(DeliveryStatus.Cancelled);
        res.DeliveryId.Should()
            .Be(delivery.DeliveryId);
        res.OrderId.Should()
            .Be(delivery.OrderId);

        Received.InOrder(() =>
        {
            _deliveryRepository.BeginTransactionAsync(CancellationToken.None);
            _eventPublisher.PublishAsync(
                Arg.Is<DeliveryCancelled>(m => m.OrderId == delivery.OrderId),
                CancellationToken.None);
            _deliveryRepository.SaveChangesAsync(CancellationToken.None);
            _deliveryRepository.CommitTransactionAsync(CancellationToken.None);
        });

        await _deliveryRepository.DidNotReceive()
            .RollbackTransactionAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Проверяет возврат null и откат транзакции при отмене отсутствующей доставки.
    /// </summary>
    /// <returns>Задача выполнения проверки.</returns>
    [Fact]
    public async Task CancelDeliveryThatDontExist()
    {
        var deliveryId = Guid.NewGuid();

        _deliveryRepository.GetByIdForUpdateAsync(deliveryId, CancellationToken.None)
            .Returns(Task.FromResult<Delivery?>(null));

        var res = await _deliveryService.CancelDelivery(deliveryId, CancellationToken.None);

        res.Should()
            .BeNull();

        await _deliveryRepository.Received(1).BeginTransactionAsync(CancellationToken.None);
        await _deliveryRepository.Received(1).RollbackTransactionAsync(CancellationToken.None);
        await _eventPublisher.DidNotReceive().PublishAsync(Arg.Any<DeliveryCancelled>(), Arg.Any<CancellationToken>());
        await _deliveryRepository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await _deliveryRepository.DidNotReceive().CommitTransactionAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Проверяет отказ в отмене доставки из неподходящего статуса и откат транзакции.
    /// </summary>
    /// <param name="initialStatus">Начальный статус доставки.</param>
    /// <returns>Задача выполнения проверки.</returns>
    [Theory]
    [InlineData(DeliveryStatus.Delivered)]
    [InlineData(DeliveryStatus.Cancelled)]
    public async Task CancelDeliveryWithIncorrectStatus(DeliveryStatus initialStatus)
    {
        var delivery = CreateDelivery(initialStatus);

        _deliveryRepository.GetByIdForUpdateAsync(delivery.DeliveryId, CancellationToken.None)
            .Returns(delivery);

        Func<Task> action = () => _deliveryService.CancelDelivery(delivery.DeliveryId, CancellationToken.None);
        await action.Should()
            .ThrowAsync<InvalidDeliveryStatusException>();

        await _deliveryRepository.Received(1).BeginTransactionAsync(CancellationToken.None);
        await _deliveryRepository.Received(1).RollbackTransactionAsync(CancellationToken.None);
        await _eventPublisher.DidNotReceive().PublishAsync(Arg.Any<DeliveryCancelled>(), Arg.Any<CancellationToken>());
        await _deliveryRepository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await _deliveryRepository.DidNotReceive().CommitTransactionAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Проверяет порядок блокировки, запоминания и отмены доставки по заказу.
    /// </summary>
    /// <returns>Задача выполнения проверки.</returns>
    [Fact]
    public async Task CancelForOrderAsyncLocksRemembersAndCancelsInOrder()
    {
        var orderId = Guid.NewGuid();

        await _deliveryService.CancelForOrderAsync(orderId, CancellationToken.None);

        Received.InOrder(() =>
        {
            _deliveryRepository.LockOrderAsync(orderId, CancellationToken.None);
            _deliveryRepository.RememberCancellationAsync(orderId, CancellationToken.None);
            _deliveryRepository.CancelForOrderAsync(orderId, CancellationToken.None);
        });
    }

    /// <summary>
    /// Проверяет пропуск создания доставки, если отмена заказа уже запомнена.
    /// </summary>
    /// <returns>Задача выполнения проверки.</returns>
    [Fact]
    public async Task CreateForOrderAsyncWhenCancellationRememberedReturnsNull()
    {
        var orderId = Guid.NewGuid();

        _deliveryRepository.IsCancellationRememberedAsync(orderId, CancellationToken.None)
            .Returns(true);

        var res = await _deliveryService.CreateForOrderAsync(
            orderId,
            "Test",
            "test@mail.com",
            CancellationToken.None);

        res.Should()
            .BeNull();

        await _deliveryRepository.Received(1).LockOrderAsync(orderId, CancellationToken.None);
        await _deliveryRepository.DidNotReceive().ExistByOrderIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        _deliveryRepository.DidNotReceive().Add(Arg.Any<Delivery>());
        await _deliveryRepository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Проверяет отмену активной доставки и публикацию DeliveryCancelled при запросе отмены от саги.
    /// </summary>
    /// <param name="initialStatus">Начальный статус доставки.</param>
    /// <returns>Задача выполнения проверки.</returns>
    [Theory]
    [InlineData(DeliveryStatus.Pending)]
    [InlineData(DeliveryStatus.InTransit)]
    public async Task HandleCancellationRequestCancelsActiveDeliveryAndPublishesDeliveryCancelled(
        DeliveryStatus initialStatus)
    {
        var delivery = CreateDelivery(initialStatus);

        _deliveryRepository.GetByOrderIdForUpdateAsync(delivery.OrderId, CancellationToken.None)
            .Returns(delivery);

        await _deliveryService.HandleCancellationRequestAsync(delivery.OrderId, CancellationToken.None);

        delivery.Status.Should().Be(DeliveryStatus.Cancelled);
        delivery.FinishedAt.Should().NotBeNull();

        await _deliveryRepository.Received(1).LockOrderAsync(delivery.OrderId, CancellationToken.None);
        await _eventPublisher.Received(1).PublishAsync(
            Arg.Is<DeliveryCancelled>(m => m.OrderId == delivery.OrderId),
            CancellationToken.None);
        await _eventPublisher.DidNotReceive().PublishAsync(
            Arg.Any<DeliveryCompleted>(),
            Arg.Any<CancellationToken>());
        await _deliveryRepository.Received(1).SaveChangesAsync(CancellationToken.None);
    }

    /// <summary>
    /// Проверяет публикацию DeliveryCompleted при запросе отмены уже доставленного заказа.
    /// </summary>
    /// <returns>Задача выполнения проверки.</returns>
    [Fact]
    public async Task HandleCancellationRequestOnDeliveredPublishesDeliveryCompleted()
    {
        var delivery = CreateDelivery(DeliveryStatus.Delivered);

        _deliveryRepository.GetByOrderIdForUpdateAsync(delivery.OrderId, CancellationToken.None)
            .Returns(delivery);

        await _deliveryService.HandleCancellationRequestAsync(delivery.OrderId, CancellationToken.None);

        delivery.Status.Should().Be(DeliveryStatus.Delivered);

        await _eventPublisher.Received(1).PublishAsync(
            Arg.Is<DeliveryCompleted>(m => m.OrderId == delivery.OrderId),
            CancellationToken.None);
        await _eventPublisher.DidNotReceive().PublishAsync(
            Arg.Any<DeliveryCancelled>(),
            Arg.Any<CancellationToken>());
        await _deliveryRepository.Received(1).SaveChangesAsync(CancellationToken.None);
    }

    /// <summary>
    /// Проверяет запоминание отмены и публикацию DeliveryCancelled, если доставка ещё не создана.
    /// </summary>
    /// <returns>Задача выполнения проверки.</returns>
    [Fact]
    public async Task HandleCancellationRequestWhenDeliveryMissingRemembersAndPublishesDeliveryCancelled()
    {
        var orderId = Guid.NewGuid();

        _deliveryRepository.GetByOrderIdForUpdateAsync(orderId, CancellationToken.None)
            .Returns(Task.FromResult<Delivery?>(null));

        await _deliveryService.HandleCancellationRequestAsync(orderId, CancellationToken.None);

        await _deliveryRepository.Received(1).LockOrderAsync(orderId, CancellationToken.None);
        await _deliveryRepository.Received(1).RememberCancellationAsync(orderId, CancellationToken.None);
        await _eventPublisher.Received(1).PublishAsync(
            Arg.Is<DeliveryCancelled>(m => m.OrderId == orderId),
            CancellationToken.None);
        await _deliveryRepository.Received(1).SaveChangesAsync(CancellationToken.None);
    }

    private static Delivery CreateDelivery(DeliveryStatus status)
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
                throw new ArgumentOutOfRangeException(nameof(status));
        }

        return delivery;
    }
}
