using System.Data;
using Common.Abstractions;
using Common.Application.Pagination;
using Common.Messaging;
using Deliveries.Application.Deliveries.Jobs;
using Deliveries.Application.Deliveries.Repositories;
using Deliveries.Application.Deliveries.Services;
using Deliveries.Infrastructure.Deliveries.Messaging.Consumers;
using Deliveries.Infrastructure.Deliveries.Repositories;
using Deliveries.Infrastructure.Persistance;
using FluentValidation;
using MassTransit;
using MassTransit.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderProject.IntegrationTests.Infrastructure;
using Orders.Contracts.Deliveries;
using Testcontainers.PostgreSql;

namespace OrderProject.IntegrationTests.Deliveries;

/// <summary>
/// Поднимает контейнер PostgreSQL, DI-контейнер Deliveries, EF Outbox/Inbox и MassTransit TestHarness.
/// </summary>
public class DeliveriesIntegrationFixture : IAsyncLifetime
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
    /// Возвращает сборщик исходящих событий, доставленных из EF Outbox в шину.
    /// </summary>
    public ObservedEvents ObservedEvents => Services.GetRequiredService<ObservedEvents>();

    /// <summary>
    /// Ожидает выполнения асинхронного условия в БД или шине в пределах таймаута.
    /// </summary>
    /// <param name="condition">Проверяемое условие.</param>
    /// <param name="timeout">Таймаут ожидания.</param>
    /// <returns><see langword="true"/>, если условие выполнилось до истечения таймаута.</returns>
    public static async Task<bool> WaitUntilAsync(Func<Task<bool>> condition, TimeSpan? timeout = null)
    {
        var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(10));

        while (DateTime.UtcNow < deadline)
        {
            if (await condition())
            {
                return true;
            }

            await Task.Delay(50);
        }

        return await condition();
    }

    /// <summary>
    /// Создаёт новый DI-scope для изолированной работы с <see cref="DeliveryDbContext"/> и сервисами.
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
                ["ConnectionStrings:DeliveryDb"] = _postgres.GetConnectionString(),
            })
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddSingleton<ObservedEvents>();
        services.AddLogging();

        services.AddDbContext<DeliveryDbContext>();
        services.AddScoped<IDeliveryService, DeliveryService>();
        services.AddScoped<IDeliveryRepository, DeliveryRepository>();
        services.AddScoped<IValidator<PaginatedRequest>, PaginatedRequestValidator>();
        services.AddScoped<IEventPublisher, MassTransitEventPublisher>();
        services.AddScoped<DailyDeliveryReportJob>();

        services.AddMassTransitTestHarness(x =>
        {
            x.SetTestTimeouts(testTimeout: TimeSpan.FromSeconds(30), testInactivityTimeout: TimeSpan.FromSeconds(15));

            x.AddConsumer<OrderCreatedConsumer>();
            x.AddConsumer<OrderCancelledConsumer>();
            x.AddConsumer<CancelDeliveryForOrderConsumer>();
            x.AddConsumer<GenerateDailyDeliveryReportConsumer>();

            x.AddConsumer<ObservedEventConsumer<DeliveryStarted>>();
            x.AddConsumer<ObservedEventConsumer<DeliveryCompleted>>();
            x.AddConsumer<ObservedEventConsumer<DeliveryCancelled>>();

            x.AddEntityFrameworkOutbox<DeliveryDbContext>(o =>
            {
                o.UsePostgres();
                o.IsolationLevel = IsolationLevel.ReadCommitted;
                o.UseBusOutbox();
                o.QueryDelay = TimeSpan.FromMilliseconds(100);
                o.DuplicateDetectionWindow = TimeSpan.FromHours(24);
            });

            x.UsingInMemory((context, cfg) =>
            {
                cfg.ReceiveEndpoint("delivery-orders", endpoint =>
                {
                    endpoint.UseEntityFrameworkOutbox<DeliveryDbContext>(context);
                    endpoint.ConfigureConsumer<OrderCreatedConsumer>(context);
                });

                cfg.ReceiveEndpoint("delivery-order-cancellations", endpoint =>
                {
                    endpoint.UseEntityFrameworkOutbox<DeliveryDbContext>(context);
                    endpoint.ConfigureConsumer<OrderCancelledConsumer>(context);
                });

                cfg.ReceiveEndpoint("delivery-order-cancellation-requests", endpoint =>
                {
                    endpoint.UseEntityFrameworkOutbox<DeliveryDbContext>(context);
                    endpoint.ConfigureConsumer<CancelDeliveryForOrderConsumer>(context);
                });

                cfg.ReceiveEndpoint("delivery-daily-reports", endpoint =>
                {
                    endpoint.UseEntityFrameworkOutbox<DeliveryDbContext>(context);
                    endpoint.ConfigureConsumer<GenerateDailyDeliveryReportConsumer>(context);
                });

                cfg.ReceiveEndpoint("deliveries-test-observer", endpoint =>
                {
                    endpoint.ConfigureConsumer<ObservedEventConsumer<DeliveryStarted>>(context);
                    endpoint.ConfigureConsumer<ObservedEventConsumer<DeliveryCompleted>>(context);
                    endpoint.ConfigureConsumer<ObservedEventConsumer<DeliveryCancelled>>(context);
                });
            });
        });

        Services = services.BuildServiceProvider();

        await using (var scope = Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<DeliveryDbContext>();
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
