using Common.Abstractions;
using Common.Application.Pagination;
using Common.Messaging;
using FluentValidation;
using MassTransit;
using MassTransit.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Orders.Application.Orders.Models;
using Orders.Application.Orders.Repositories;
using Orders.Application.Orders.Services;
using Orders.Application.Orders.Validators;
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
    /// Создаёт новый DI-scope для изолированной работы с <see cref="OrderDbContext"/> и сервисами.
    /// </summary>
    /// <returns>Новый асинхронный scope.</returns>
    public AsyncServiceScope CreateScope() => Services.CreateAsyncScope();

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
        services.AddLogging();

        services.AddDbContext<OrderDbContext>();
        services.AddScoped<IOrderService, OrderService>();
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IValidator<OrderUpsertModel>, OrderUpsertModelValidator>();
        services.AddScoped<IValidator<PaginatedRequest>, PaginatedRequestValidator>();
        services.AddScoped<IEventPublisher, MassTransitEventPublisher>();

        services.AddMassTransitTestHarness(x =>
        {
            x.AddPublishMessageScheduler();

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
                o.QueryDelay = TimeSpan.FromMilliseconds(200);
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
