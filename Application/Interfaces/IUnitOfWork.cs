using LibApp.Core.Entities;

namespace LibApp.Application.Interfaces;

public interface IUnitOfWork : IDisposable
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
    Task BeginTransactionAsync(CancellationToken cancellationToken = default);
    Task CommitTransactionAsync(CancellationToken cancellationToken = default);
    Task RollbackTransactionAsync(CancellationToken cancellationToken = default);
    IRepository<TEntity> GetRepository<TEntity>() where TEntity : class, IEntity;

    /// <summary>
    /// Выполняет действие в транзакции. Автоматически коммитит при успехе и откатывает при исключении.
    /// Если транзакция уже открыта (вложенный вызов) — просто выполняет действие без создания новой.
    /// </summary>
    Task ExecuteInTransactionAsync(Func<Task> action, CancellationToken cancellationToken = default);

    /// <summary>
    /// Выполняетraw SQL-запрос и возвращает результаты как список объектов типа T.
    /// Используется для специфичных СУБД-конструкций (например, FOR UPDATE SKIP LOCKED).
    /// </summary>
    Task<List<T>> ExecuteSqlRawAsync<T>(string sql, params object[] parameters) where T : class;

    /// <summary>
    /// Выполняет запрос pending-сообщений outbox (FOR UPDATE SKIP LOCKED) и
    /// возвращает готовые объекты <see cref="OutboxMessage"/>. Использует DTO с
    /// примитивными свойствами, т.к. SqlQueryRaw не поддерживает value-object Id.
    /// </summary>
    Task<List<OutboxMessage>> ExecuteOutboxQueryAsync(string sql, CancellationToken cancellationToken = default, params object[] parameters);
}