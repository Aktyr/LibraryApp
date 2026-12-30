namespace LibApp.Infrastructure.Db;

using LibApp.Core.Entities;
using LibApp.Core.Enums;
using System.Data;
using System.Data.Common;

public class UnitOfWork : IUnitOfWork
{
    private readonly DbContext _context;
    private IDbContextTransaction? _transaction;
    private readonly Dictionary<Type, object> _repositories = [];

    public UnitOfWork(DbContext context)
    {
        _context = context;
    }

    public IRepository<TEntity> GetRepository<TEntity>() where TEntity : class, IEntity
    {
        var type = typeof(TEntity);
        if (!_repositories.ContainsKey(type))
        {
            _repositories[type] = new UniversalRepository<TEntity>(_context);
        }
        return (IRepository<TEntity>)_repositories[type];
    }

    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        return await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        // Защита от повторного открытия транзакции
        if (_transaction != null)
            throw new InvalidOperationException("Transaction already started.");

        _transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
    }


    public async Task CommitTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (_transaction != null)
        {
            await _transaction.CommitAsync(cancellationToken);
            await _transaction.DisposeAsync();
            _transaction = null;
        }
    }

    public async Task RollbackTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (_transaction != null)
        {
            await _transaction.RollbackAsync(cancellationToken);
            await _transaction.DisposeAsync();
            _transaction = null;
        }
    }

    public async Task ExecuteInTransactionAsync(Func<Task> action, CancellationToken cancellationToken = default)
    {
        // Вложенные вызовы безопасны: если транзакция уже открыта — действие выполняется в её рамках.
        // Это позволяет вызывать команды друг из друга без риска InvalidOperationException из BeginTransactionAsync.
        if (_transaction != null)
        {
            await action();
            return;
        }

        await BeginTransactionAsync(cancellationToken);
        try
        {
            await action();

            // ВАЖНО: Принудительно сохраняем ВСЕ изменения (включая AuditLog),
            // которые могли быть добавлены в самом конце (после ручного SaveChangesAsync)
            await SaveChangesAsync(cancellationToken);

            await CommitTransactionAsync(cancellationToken);
        }
        catch
        {
            await RollbackTransactionAsync(cancellationToken);
            throw;
        }
    }

    public async Task<List<T>> ExecuteSqlRawAsync<T>(string sql, params object[] parameters) where T : class
    {
        return await _context.Database.SqlQueryRaw<T>(sql, parameters).ToListAsync();
    }

    public async Task<List<OutboxMessage>> ExecuteOutboxQueryAsync(string sql, CancellationToken cancellationToken = default, params object[] parameters)
    {
        // Чтение через сырой DbCommand + DbDataReader, обходя маппинг сущностей EF Core:
        // SqlQueryRaw не поддерживает value-object Id и требует unsealed тип с virtual-свойствами.
        using var command = _context.Database.GetDbConnection().CreateCommand();
        command.CommandText = sql;
        for (var i = 0; i < parameters.Length; i++)
        {
            var param = command.CreateParameter();
            param.ParameterName = $"p{i}";
            param.Value = parameters[i] ?? DBNull.Value;
            command.Parameters.Add(param);
        }

        var wasOpen = command.Connection.State == ConnectionState.Open;
        if (!wasOpen)
            await command.Connection.OpenAsync();

        try
        {
            using var reader = await command.ExecuteReaderAsync(cancellationToken);
            var results = new List<OutboxMessage>();
            while (await reader.ReadAsync())
            {
                results.Add(new OutboxMessage
                {
                    Id = new Id(reader.GetGuid(0)),
                    CreatedAt = reader.GetDateTime(1),
                    ProcessedAt = reader.IsDBNull(2) ? null : reader.GetDateTime(2),
                    Status = Enum.Parse<OutboxStatus>(reader.GetString(3)),
                    EmailTo = reader.GetString(4),
                    Subject = reader.GetString(5),
                    Body = reader.GetString(6),
                    IsHtml = reader.GetBoolean(7),
                    Attempts = reader.GetInt32(8),
                    MaxAttempts = reader.GetInt32(9),
                    LastError = reader.IsDBNull(10) ? null : reader.GetString(10),
                    NextAttemptAt = reader.IsDBNull(11) ? null : reader.GetDateTime(11),
                    MessageType = reader.GetString(12)
                });
            }
            return results;
        }
        finally
        {
            if (!wasOpen)
                await command.Connection.CloseAsync();
        }
    }

    public async Task<bool> TryAcquireLeaderLock(string serviceName, string instanceId, CancellationToken ct = default)
    {
        await BeginTransactionAsync(ct);
        try
        {
            var connection = _context.Database.GetDbConnection();
            if (connection.State != ConnectionState.Open)
                await connection.OpenAsync(ct);

            using var cmd = connection.CreateCommand();
            cmd.Transaction = _transaction!.GetDbTransaction();
            cmd.CommandText = @"
                SELECT id FROM library.""ServiceLeader""
                WHERE ""ServiceName"" = @p0
                FOR UPDATE SKIP LOCKED";
            var p0 = cmd.CreateParameter();
            p0.ParameterName = "@p0";
            p0.Value = serviceName;
            cmd.Parameters.Add(p0);

            var result = await cmd.ExecuteScalarAsync(ct);
            if (result == null)
            {
                await RollbackTransactionAsync(ct);
                return false;
            }

            // Обновляем LockedAt и LockedBy (heartbeat)
            using var updateCmd = connection.CreateCommand();
            updateCmd.Transaction = _transaction!.GetDbTransaction();
            updateCmd.CommandText = @"
                UPDATE library.""ServiceLeader""
                SET ""LockedAt"" = @p0, ""LockedBy"" = @p1
                WHERE ""ServiceName"" = @p2";
            var up0 = updateCmd.CreateParameter();
            up0.ParameterName = "@p0";
            up0.Value = DateTime.UtcNow;
            updateCmd.Parameters.Add(up0);
            var up1 = updateCmd.CreateParameter();
            up1.ParameterName = "@p1";
            up1.Value = instanceId;
            updateCmd.Parameters.Add(up1);
            var up2 = updateCmd.CreateParameter();
            up2.ParameterName = "@p2";
            up2.Value = serviceName;
            updateCmd.Parameters.Add(up2);
            await updateCmd.ExecuteNonQueryAsync(ct);

            await SaveChangesAsync(ct);
            await CommitTransactionAsync(ct);
            return true;
        }
        catch
        {
            await RollbackTransactionAsync(ct);
            throw;
        }
    }

    public async Task ReleaseLeaderLock(string serviceName, CancellationToken ct = default)
    {
        await BeginTransactionAsync(ct);
        try
        {
            var connection = _context.Database.GetDbConnection();
            if (connection.State != ConnectionState.Open)
                await connection.OpenAsync(ct);

            using var cmd = connection.CreateCommand();
            cmd.Transaction = _transaction!.GetDbTransaction();
            cmd.CommandText = @"
                UPDATE library.""ServiceLeader""
                SET ""LockedAt"" = @p0, ""LockedBy"" = NULL
                WHERE ""ServiceName"" = @p1";
            var p0 = cmd.CreateParameter();
            p0.ParameterName = "@p0";
            p0.Value = DateTime.MinValue;
            cmd.Parameters.Add(p0);
            var p1 = cmd.CreateParameter();
            p1.ParameterName = "@p1";
            p1.Value = serviceName;
            cmd.Parameters.Add(p1);
            await cmd.ExecuteNonQueryAsync(ct);

            await SaveChangesAsync(ct);
            await CommitTransactionAsync(ct);
        }
        catch
        {
            await RollbackTransactionAsync(ct);
            throw;
        }
    }

    public void Dispose()
    {
        _transaction?.Dispose();
    }
}