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

    /// <summary>
    /// Пытается capturar блокировку лидера для фонового сервиса через
    /// <c>SELECT ... FOR UPDATE SKIP LOCKED</c>. Возвращает <c>true</c>, если
    /// блокировка получена (этот инстанс — лидер), иначе <c>false</c>.
    /// Блокировка удерживается до вызова <see cref="ReleaseLeaderLock"/> или
    /// завершения транзакции (падение инстанса освобождает блокировку).
    /// </summary>
    Task<bool> TryAcquireLeaderLock(string serviceName, string instanceId, CancellationToken ct = default);

    /// <summary>
    /// Освобождает блокировку лидера для сервиса.
    /// </summary>
    Task ReleaseLeaderLock(string serviceName, CancellationToken ct = default);
}