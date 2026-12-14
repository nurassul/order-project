using System.Collections.Concurrent;
using MassTransit;

namespace OrderProject.IntegrationTests.Infrastructure;

/// <summary>
/// Собирает события, реально доставленные из EF Core Outbox в шину MassTransit.
/// </summary>
public sealed class ObservedEvents
{
    private readonly ConcurrentQueue<object> _messages = new();

    /// <summary>
    /// Регистрирует полученное из шины сообщение.
    /// </summary>
    /// <param name="message">Полученное сообщение.</param>
    public void Record(object message) => _messages.Enqueue(message);

    /// <summary>
    /// Проверяет, было ли уже получено сообщение, удовлетворяющее условию.
    /// </summary>
    /// <typeparam name="T">Тип сообщения.</typeparam>
    /// <param name="predicate">Условие отбора.</param>
    /// <returns><see langword="true"/>, если сообщение найдено.</returns>
    public bool Has<T>(Func<T, bool> predicate)
        where T : class =>
        _messages.OfType<T>().Any(predicate);

    /// <summary>
    /// Возвращает количество полученных сообщений, удовлетворяющих условию.
    /// </summary>
    /// <typeparam name="T">Тип сообщения.</typeparam>
    /// <param name="predicate">Условие отбора.</param>
    /// <returns>Число подходящих сообщений.</returns>
    public int Count<T>(Func<T, bool> predicate)
        where T : class =>
        _messages.OfType<T>().Count(predicate);

    /// <summary>
    /// Ожидает появления указанного числа сообщений в шине в пределах таймаута.
    /// </summary>
    /// <typeparam name="T">Тип сообщения.</typeparam>
    /// <param name="predicate">Условие отбора.</param>
    /// <param name="expectedCount">Минимальное ожидаемое количество.</param>
    /// <param name="timeout">Таймаут ожидания.</param>
    /// <returns><see langword="true"/>, если получено не меньше указанного числа сообщений.</returns>
    public async Task<bool> WaitForCountAsync<T>(Func<T, bool> predicate, int expectedCount, TimeSpan? timeout = null)
        where T : class
    {
        var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(10));

        while (DateTime.UtcNow < deadline)
        {
            if (Count(predicate) >= expectedCount)
            {
                return true;
            }

            await Task.Delay(50);
        }

        return Count(predicate) >= expectedCount;
    }

    /// <summary>
    /// Ожидает появления сообщения в шине в пределах таймаута.
    /// </summary>
    /// <typeparam name="T">Тип сообщения.</typeparam>
    /// <param name="predicate">Условие отбора.</param>
    /// <param name="timeout">Таймаут ожидания.</param>
    /// <returns><see langword="true"/>, если сообщение получено до истечения таймаута.</returns>
    public async Task<bool> WaitForAsync<T>(Func<T, bool> predicate, TimeSpan? timeout = null)
        where T : class
    {
        var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(10));

        while (DateTime.UtcNow < deadline)
        {
            if (Has(predicate))
            {
                return true;
            }

            await Task.Delay(50);
        }

        return Has(predicate);
    }
}

/// <summary>
/// Тестовый консьюмер-наблюдатель для проверки доставки исходящих Outbox-сообщений.
/// </summary>
/// <typeparam name="TMessage">Тип наблюдаемого сообщения.</typeparam>
public sealed class ObservedEventConsumer<TMessage> : IConsumer<TMessage>
    where TMessage : class
{
    private readonly ObservedEvents _events;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="ObservedEventConsumer{TMessage}"/>.
    /// </summary>
    /// <param name="events">Хранилище полученных событий.</param>
    public ObservedEventConsumer(ObservedEvents events)
    {
        _events = events;
    }

    /// <inheritdoc />
    public Task Consume(ConsumeContext<TMessage> context)
    {
        _events.Record(context.Message);
        return Task.CompletedTask;
    }
}
