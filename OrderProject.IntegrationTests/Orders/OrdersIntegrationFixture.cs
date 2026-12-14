using Common.Abstractions;
using Common.Application.Pagination;
using Common.Messaging;
using FluentValidation;
using MassTransit;
using MassTransit.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderProject.IntegrationTests.Infrastructure;
using Orders.Application.Orders.Models;
using Orders.Application.Orders.Repositories;
using Orders.Application.Orders.Services;
using Orders.Application.Orders.Validators;
using Orders.Contracts.Deliveries;
using Orders.Contracts.Orders;
using Orders.Infrastructure.Orders.Messaging.Sagas;
using Orders.Infrastructure.Orders.Repositories;
using Orders.Infrastructure.Persistence;
using Testcontainers.PostgreSql;

namespace OrderProject.IntegrationTests.Orders;

/// <summary>
/// Поднимает контейнер PostgreSQL, DI-контейнер Orders, EF Outbox и MassTransit TestHarness.
/// </summary>
public class OrdersIntegrationFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:15-alpine")
        .Build();

    /// <summary>
    /// Возвращает корневой провайдер сервисов для создания scope в тестах.
    /// </summary>
    public ServiceProvider Services { get; private set; } = null!;

    /// <summary>
    /// Возвращает тестовую шину MassTransit.
    /// </summary>
    public ITestHarness Harness => Services.GetRequiredService<ITestHarness>();

    /// <summary>
    /// Возвращает тест-харнес саги <see cref="OrderStateMachine"/>.
    /// </summary>
    public ISagaStateMachineTestHarness<OrderStateMachine, OrderState> SagaHarness =>
        Harness.GetSagaStateMachineHarness<OrderStateMachine, OrderState>();

    /// <summary>
    /// Возвращает сборщик исходящих событий, доставленных из EF Outbox в шину.
    /// </summary>
    public ObservedEvents ObservedEvents => Services.GetRequiredService<ObservedEvents>();

    /// <summary>
    /// Создаёт новый DI-scope для изолированной работы с <see cref="OrderDbContext"/> и сервисами.
    /// </summary>
    /// <returns>Новый асинхронный scope.</returns>
    public AsyncServiceScope CreateScope() => Services.CreateAsyncScope();

    /// <summary>
    /// Ожидает, пока сага заказа окажется в указанном состоянии.
    /// </summary>
    /// <param name="orderId">Идентификатор заказа.</param>
    /// <param name="stateSelector">Ожидаемое состояние саги.</param>
    /// <param name="timeout">Таймаут ожидания.</param>
    /// <returns>Идентификатор саги или <see langword="null"/> при истечении таймаута.</returns>
    public async Task<Guid?> WaitForSagaStateAsync(
        Guid orderId,
        Func<OrderStateMachine, State> stateSelector,
        TimeSpan? timeout = null)
    {
        var expectedState = stateSelector(SagaHarness.StateMachine).Name;
        var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(10));

        while (DateTime.UtcNow < deadline)
        {
            await using var scope = CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<OrderDbContext>();
            var state = await db.Set<OrderState>()
                .AsNoTracking()
                .SingleOrDefaultAsync(s => s.CorrelationId == orderId);

            if (state is not null && state.CurrentState == expectedState)
            {
                return state.CorrelationId;
            }

            await Task.Delay(50);
        }

        return null;
    }

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:OrdersDb"] = _postgres.GetConnectionString(),
            })
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddSingleton<ObservedEvents>();
        services.AddLogging();

        services.AddDbContext<OrderDbContext>();
        services.AddScoped<IOrderService, OrderService>();
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IValidator<OrderUpsertModel>, OrderUpsertModelValidator>();
        services.AddScoped<IValidator<PaginatedRequest>, PaginatedRequestValidator>();
        services.AddScoped<IEventPublisher, MassTransitEventPublisher>();

        services.AddMassTransitTestHarness(x =>
        {
            x.SetTestTimeouts(testTimeout: TimeSpan.FromSeconds(30), testInactivityTimeout: TimeSpan.FromSeconds(15));
            x.AddPublishMessageScheduler();

            x.AddConsumer<ObservedEventConsumer<OrderCancelled>>();
            x.AddConsumer<ObservedEventConsumer<CancelDeliveryForOrder>>();

            x.AddSagaStateMachine<OrderStateMachine, OrderState>()
                .EntityFrameworkRepository(repository =>
                {
                    repository.ConcurrencyMode = ConcurrencyMode.Pessimistic;
                    repository.ExistingDbContext<OrderDbContext>();
                    repository.UsePostgres();
                });

            x.AddEntityFrameworkOutbox<OrderDbContext>(o =>
            {
                o.UsePostgres();
                o.UseBusOutbox();
                o.QueryDelay = TimeSpan.FromMilliseconds(100);
                o.DuplicateDetectionWindow = TimeSpan.FromHours(24);
            });

            x.UsingInMemory((context, cfg) =>
            {
                cfg.UsePublishMessageScheduler();

                cfg.ReceiveEndpoint("order-state", endpoint =>
                {
                    endpoint.UseEntityFrameworkOutbox<OrderDbContext>(context);
                    endpoint.ConfigureSaga<OrderState>(context);
                });

                cfg.ReceiveEndpoint("orders-test-observer", endpoint =>
                {
                    endpoint.ConfigureConsumer<ObservedEventConsumer<OrderCancelled>>(context);
                    endpoint.ConfigureConsumer<ObservedEventConsumer<CancelDeliveryForOrder>>(context);
                });
            });
        });

        Services = services.BuildServiceProvider();

        await using (var scope = Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OrderDbContext>();
            await db.Database.MigrateAsync();
        }

        await Harness.Start();
    }

    /// <inheritdoc />
    public async Task DisposeAsync()
    {
        if (Services is not null)
        {
            await Harness.Stop();
            await Services.DisposeAsync();
        }

        await _postgres.DisposeAsync();
    }
}
