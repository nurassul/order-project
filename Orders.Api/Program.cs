using Common.Abstractions;
using Common.Application.Pagination;
using Common.Messaging;
using FluentValidation;
using Hangfire;
using Hangfire.PostgreSql;
using MassTransit;
using MassTransit.Logging;
using Microsoft.EntityFrameworkCore;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Orders.Api.ExceptionsHandler;
using Orders.Api.Grpc;
using Orders.Api.Hangfire;
using Orders.Api.Jobs;
using Orders.Application.Orders.Models;
using Orders.Application.Orders.Repositories;
using Orders.Application.Orders.Services;
using Orders.Application.Orders.Validators;
using Orders.Infrastructure.Orders.Messaging.Sagas;
using Orders.Infrastructure.Orders.Repositories;
using Orders.Infrastructure.Persistence;
using Serilog;
using Serilog.Formatting.Compact;

var builder = WebApplication.CreateBuilder(args);

var serviceName = "Orders.Api";

var otelExporter = builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"] ??
                   throw new InvalidOperationException("Не задан OTEL_EXPORTER_OTLP_ENDPOINT");

var metadataAddress = builder.Configuration["METADATA_ADDRESS_KEYCLOAK"] ??
                      throw new InvalidOperationException("Не задан METADATA_ADDRESS_KEYCLOAK");

var validIssuer = builder.Configuration["VALID_ISSUER"] ??
                  throw new InvalidOperationException("Не задан VALID_ISSUER");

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

// Конфигурация Keycloak
builder.Services.AddAuthentication("Bearer")
    .AddJwtBearer(options =>
    {
        options.MetadataAddress = metadataAddress;
        options.TokenValidationParameters.ValidIssuer = validIssuer;
        options.Audience = "orders-api";
        options.RequireHttpsMetadata = false;
        options.MapInboundClaims = false;
        options.TokenValidationParameters.RoleClaimType = "app_role";
    });

builder.Services.AddGrpc();

builder.Services.AddOpenApi();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<IOrderRepository, OrderRepository>();
builder.Services.AddScoped<IValidator<OrderUpsertModel>, OrderUpsertModelValidator>();
builder.Services.AddScoped<IValidator<PaginatedRequest>, PaginatedRequestValidator>();
builder.Services.AddScoped<IEventPublisher, MassTransitEventPublisher>();

builder.Services.AddDbContext<OrderDbContext>();

var ordersDb = builder.Configuration.GetConnectionString("OrdersDb")
               ?? throw new InvalidOperationException("Не задано подключение OrdersDb");

builder.Services.AddHangfire(config =>
    config.UsePostgreSqlStorage(storage => storage.UseNpgsqlConnection(ordersDb)));

builder.Services.AddHangfireServer();

builder.Services.AddExceptionHandler<ValidationExceptionHandler>();
builder.Services.AddProblemDetails();

builder.Services.AddMassTransit(x =>
{
    var schedulerAddress = new Uri("queue:order-scheduler");

    x.AddMessageScheduler(schedulerAddress);
    x.AddHangfireConsumers();

    // Конфигурация Cаги
    x.AddSagaStateMachine<OrderStateMachine, OrderState>()
        .EntityFrameworkRepository(repository =>
        {
            repository.ConcurrencyMode = ConcurrencyMode.Pessimistic;
            repository.ExistingDbContext<OrderDbContext>();
            repository.UsePostgres();
        });


    // Конфигурация RabbitMQ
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

        cfg.UseMessageScheduler(schedulerAddress);

        cfg.ReceiveEndpoint("order-scheduler", endpoint =>
        {
            endpoint.UseMessageRetry(retry => retry.Intervals(
                TimeSpan.FromSeconds(1),
                TimeSpan.FromSeconds(5)));
            endpoint.ConfigureHangfireConsumers(context);
        });


        cfg.ReceiveEndpoint("order-state", endpoint =>
        {
            endpoint.UseMessageRetry(retry => retry.Intervals(
                TimeSpan.FromSeconds(1),
                TimeSpan.FromSeconds(5)));

            endpoint.UseEntityFrameworkOutbox<OrderDbContext>(context);
            endpoint.ConfigureSaga<OrderState>(context);
        });

    });

    x.AddEntityFrameworkOutbox<OrderDbContext>(o =>
    {
        o.UsePostgres();

        o.UseBusOutbox();

        o.QueryDelay = TimeSpan.FromSeconds(1);
        o.DuplicateDetectionWindow = TimeSpan.FromHours(24);

    });
});


var app = builder.Build();
app.UseSerilogRequestLogging();

app.UseExceptionHandler();

app.MapGrpcService<OrdersGrpcService>();

var recurringJobs = app.Services.GetRequiredService<IRecurringJobManager>();

recurringJobs.AddOrUpdate<RequestDailyDeliveryReportJob>(
    "daily-delivery-report",
    job => job.RunAsync(CancellationToken.None),
    "5 0 * * *",
    new RecurringJobOptions { TimeZone = TimeZoneInfo.Utc });

if (app.Configuration.GetValue<bool>("Database:ApplyMigrations"))
{
    using var scope = app.Services.CreateScope();

    var db = scope.ServiceProvider
        .GetRequiredService<OrderDbContext>();

    await db.Database.MigrateAsync();
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.UseHangfireDashboard("/hangfire", new DashboardOptions
{
    Authorization = new[] {new AdminDashboardAuthorizationFilter() },
});

app.Run();
