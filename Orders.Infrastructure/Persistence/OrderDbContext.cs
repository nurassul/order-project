using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Orders.Domain.Orders;

namespace Orders.Infrastructure.Persistence;

/// <summary>
/// Предоставляет доступ к заказам и отслеживает изменения для сохранения в базе данных.
/// </summary>
public class OrderDbContext : DbContext
{
    private readonly IConfiguration _configuration;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="OrderDbContext"/>.
    /// </summary>
    /// <param name="configuration"></param>
    public OrderDbContext(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    /// <summary>
    /// Возвращает получает набор заказов для выполнения запросов и изменения данных.
    /// </summary>
    public DbSet<Order> Orders => Set<Order>();

    /// <summary>
    /// Конфигурация DbContext инкапсулированная.
    /// </summary>
    /// <param name="optionsBuilder"></param>
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder
            .UseNpgsql(_configuration.GetConnectionString("OrdersDb"))
            .UseLoggerFactory(CreateLoggerFactory())
            .EnableSensitiveDataLogging();
    }

    /// <summary>
    /// Создания логгера для DbContext
    /// </summary>
    public ILoggerFactory CreateLoggerFactory() =>
        LoggerFactory.Create(builder => builder.AddConsole());


    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(OrderDbContext).Assembly);

        modelBuilder.AddInboxStateEntity();
        modelBuilder.AddOutboxMessageEntity();
        modelBuilder.AddOutboxStateEntity();
    }
}
