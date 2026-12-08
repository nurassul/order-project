using Deliveries.Domain.Models;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Deliveries.Infrastructure.Persistance;

/// <summary>
/// Предоставляет доступ к базе данных доставок.
/// </summary>
public class DeliveryDbContext : DbContext
{

    private readonly IConfiguration _configuration;


    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="DeliveryDbContext"/>.
    /// </summary>
    /// <param name="configuration">Конфигурация подключения к базе данных.</param>
    public DeliveryDbContext(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    /// <summary>
    /// Возвращает набор доставок для выполнения запросов и изменения данных.
    /// </summary>
    public DbSet<Delivery> Deliveries => Set<Delivery>();

    /// <summary>
    /// Создаёт фабрику логгеров с выводом в консоль.
    /// </summary>
    /// <returns>Фабрика логгеров для контекста базы данных.</returns>
    public ILoggerFactory CreateLoggerFactory() =>
        LoggerFactory.Create(builder => builder.AddConsole());

    /// <summary>
    /// Настраивает подключение к базе данных доставок.
    /// </summary>
    /// <param name="optionsBuilder">Построитель параметров контекста базы данных.</param>
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder
            .UseNpgsql(_configuration.GetConnectionString("DeliveryDb"));
    }



    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<CancelledDeliveryOrder>().HasKey(x => x.OrderId);

        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(DeliveryDbContext).Assembly);

        modelBuilder.AddInboxStateEntity();
        modelBuilder.AddOutboxMessageEntity();
        modelBuilder.AddOutboxStateEntity();
    }
}
