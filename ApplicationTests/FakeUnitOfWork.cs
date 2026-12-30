using LibApp.Core.Entities;

namespace LibApp.ApplicationTests;

public class FakeUnitOfWork : IUnitOfWork
{
    private readonly Dictionary<Type, object> _repositories = [];
    private bool _disposed;

    public IRepository<TEntity> GetRepository<TEntity>() where TEntity : class, IEntity
    {
        var type = typeof(TEntity);
        if (!_repositories.TryGetValue(type, out object? value))
        {
            value = new FakeRepository<TEntity>();
            _repositories[type] = value;
        }
        return (IRepository<TEntity>)value;
    }

    /// <summary>Если задан — SaveChangesAsync бросает это исключение (для тестов отката).</summary>
    public Exception? SaveException { get; set; }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        if (SaveException != null) throw SaveException;
        return Task.FromResult(1);
    }


    public Task BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        // Для тестов просто заглушка
        return Task.CompletedTask;
    }

    public Task CommitTransactionAsync(CancellationToken cancellationToken = default)
    {
        return Task.CompletedTask;
    }

    public Task RollbackTransactionAsync(CancellationToken cancellationToken = default)
    {
        return Task.CompletedTask;
    }
    public async Task ExecuteInTransactionAsync(Func<Task> action, CancellationToken cancellationToken = default)
    {
        // Реальный UnitOfWork делает SaveChangesAsync перед коммитом — повторяем,
        // чтобы тесты на откат при падении SaveChanges вели себя как в проде.
        // Исключения пробрасываются наружу, как в реальной реализации.
        await action();
        await SaveChangesAsync(cancellationToken);
    }

    public Task<List<T>> ExecuteSqlRawAsync<T>(string sql, params object[] parameters) where T : class
        => Task.FromResult(new List<T>());

    public Task<List<OutboxMessage>> ExecuteOutboxQueryAsync(string sql, CancellationToken cancellationToken = default, params object[] parameters)
        => Task.FromResult(new List<OutboxMessage>());

    public Task<bool> TryAcquireLeaderLock(string serviceName, string instanceId, CancellationToken ct = default)
        => Task.FromResult(true);

    public Task ReleaseLeaderLock(string serviceName, CancellationToken ct = default)
        => Task.CompletedTask;

    public void Dispose()
    {
        _disposed = true;
    }
}