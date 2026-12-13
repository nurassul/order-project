using System.Data;
using Common.Abstractions;
using Common.Application.Pagination;
using Common.Messaging;
using Deliveries.Api.ExceptionsHandler;
using Deliveries.Application.Deliveries.Jobs;
using Deliveries.Application.Deliveries.Repositories;
using Deliveries.Application.Deliveries.Services;
using Deliveries.Infrastructure.Deliveries.Messaging.Consumers;
using Deliveries.Infrastructure.Deliveries.Repositories;
using Deliveries.Infrastructure.Persistance;
using FluentValidation;
using MassTransit;
using MassTransit.Logging;
using Microsoft.EntityFrameworkCore;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Orders.Contracts.Grpc;
using Serilog;
using Serilog.Formatting.Compact;

var builder = WebApplication.CreateBuilder(args);

var serviceName = "Deliveries.Api";

var otelExporter = builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"] ??
                   throw new InvalidOperationException("Не задан OTEL_EXPORTER_OTLP_ENDPOINT");

// Конфигурация Serilog
builder.Services.AddSerilog((_, logger) => logger
    .Enrich.FromLogContext()
    .Enrich.WithProperty("ServiceName", serviceName)
    .WriteTo.Console(new RenderedCompactJsonFormatter()));

// Конфигурация OpenTelemetry
builder.Services.AddOpenTelemetry()
    .ConfigureResource(resource => resource.AddService(serviceName))
    .WithTracing(tracing => tracing
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        .AddEntityFrameworkCoreInstrumentation()
        .AddSource(DiagnosticHeaders.DefaultListenerName)
        .AddOtlpExporter(options => { options.Endpoint = new Uri(otelExporter); }));


builder.Services.AddControllers();

// Конфигурация gRPC клиента
builder.Services.AddGrpcClient<OrdersGrpc.OrdersGrpcClient>(options =>
{
    var address = builder.Configuration["Grpc:OrdersAddress"]
                  ?? throw new InvalidOperationException("Не задан адрес Grpc:OrdersAddress");

    options.Address = new Uri(address);
});

builder.Services.AddOpenApi();
builder.Services.AddScoped<IDeliveryService, DeliveryService>();
builder.Services.AddScoped<DeliveryDetailsService>();
builder.Services.AddScoped<IDeliveryRepository, DeliveryRepository>();
builder.Services.AddScoped<IValidator<PaginatedRequest>, PaginatedRequestValidator>();
builder.Services.AddScoped<IEventPublisher, MassTransitEventPublisher>();
builder.Services.AddScoped<DailyDeliveryReportJob>();

builder.Services.AddDbContext<DeliveryDbContext>();


builder.Services.AddExceptionHandler<ValidationExceptionHandler>();
builder.Services.AddExceptionHandler<InvalidDeliveryStatusExceptionHandler>();
builder.Services.AddExceptionHandler<RpcExceptionHandler>();
builder.Services.AddProblemDetails();

builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<OrderCreatedConsumer>();
    x.AddConsumer<OrderCancelledConsumer>();
    x.AddConsumer<GenerateDailyDeliveryReportConsumer>();
    x.AddConsumer<CancelDeliveryForOrderConsumer>();

    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host(
            builder.Configuration["RabbitMq:Host"]!,
            "/",
            host =>
            {
                host.Username(
                    builder.Configuration["RabbitMq:Username"]!);

                host.Password(
                    builder.Configuration["RabbitMq:Password"]!);
            });

        cfg.ReceiveEndpoint("delivery-orders", endpoint =>
        {
            endpoint.UseMessageRetry(retry => retry.Intervals(
                TimeSpan.FromSeconds(1),
                TimeSpan.FromSeconds(5)));

            endpoint.UseEntityFrameworkOutbox<DeliveryDbContext>(context);
            endpoint.ConfigureConsumer<OrderCreatedConsumer>(context);
        });

        cfg.ReceiveEndpoint("delivery-orders-recovery", endpoint =>
        {
            endpoint.ConfigureConsumeTopology = false;
            endpoint.UseEntityFrameworkOutbox<DeliveryDbContext>(context);
            endpoint.ConfigureConsumer<OrderCreatedConsumer>(context);
        });

        cfg.ReceiveEndpoint("delivery-order-cancellations", endpoint =>
        {
            endpoint.UseMessageRetry(retry => retry.Intervals(
                TimeSpan.FromSeconds(1),
                TimeSpan.FromSeconds(5)));

            endpoint.UseEntityFrameworkOutbox<DeliveryDbContext>(context);
            endpoint.ConfigureConsumer<OrderCancelledConsumer>(context);
        });

        cfg.ReceiveEndpoint("delivery-daily-reports", endpoint =>
        {
            endpoint.UseMessageRetry(retry => retry.Intervals(
                TimeSpan.FromSeconds(1),
                TimeSpan.FromSeconds(5)));

            endpoint.UseEntityFrameworkOutbox<DeliveryDbContext>(context);
            endpoint.ConfigureConsumer<GenerateDailyDeliveryReportConsumer>(context);
        });

        cfg.ReceiveEndpoint("delivery-order-cancellation-requests", endpoint =>
        {
            endpoint.UseMessageRetry(retry => retry.Intervals(
                TimeSpan.FromSeconds(1),
                TimeSpan.FromSeconds(5)));

            endpoint.UseEntityFrameworkOutbox<DeliveryDbContext>(context);
            endpoint.ConfigureConsumer<CancelDeliveryForOrderConsumer>(context);
        });
    });

    x.AddEntityFrameworkOutbox<DeliveryDbContext>(o =>
    {
        o.UsePostgres();
        o.IsolationLevel = IsolationLevel.ReadCommitted;

        o.UseBusOutbox();

        o.QueryDelay = TimeSpan.FromSeconds(1);
        o.DuplicateDetectionWindow = TimeSpan.FromHours(24);
    });
});

var app = builder.Build();
app.UseSerilogRequestLogging();

app.UseExceptionHandler();


if (app.Configuration.GetValue<bool>("Database:ApplyMigrations"))
{
    using var scope = app.Services.CreateScope();

    var db = scope.ServiceProvider
        .GetRequiredService<DeliveryDbContext>();

    await db.Database.MigrateAsync();
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();
