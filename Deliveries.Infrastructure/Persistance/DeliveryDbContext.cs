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
    public DeliveryDbContext(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    /// <summary>
    /// Возвращает набор доставок для выполнения запросов и изменения данных.
    /// </summary>
    public DbSet<Delivery> Deliveries => Set<Delivery>();

    /// <summary>
    /// Создания логгера для DbContext
    /// </summary>
    public ILoggerFactory CreateLoggerFactory() =>
        LoggerFactory.Create(builder => builder.AddConsole());

    /// <summary>
    /// Конфигурация DbContext инкапсулированная.
    /// </summary>
    /// <param name="optionsBuilder"></param>
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder
            .UseNpgsql(_configuration.GetConnectionString("DeliveryDb"))
            .UseLoggerFactory(CreateLoggerFactory())
            .EnableSensitiveDataLogging();
    }



    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(DeliveryDbContext).Assembly);

        modelBuilder.AddInboxStateEntity();
        modelBuilder.AddOutboxMessageEntity();
        modelBuilder.AddOutboxStateEntity();
    }
}
