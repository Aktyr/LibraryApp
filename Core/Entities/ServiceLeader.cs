namespace LibApp.Core.Entities;

/// <summary>
/// Блокировка лидера для фоновых сервисов. Eine строка на сервис.
/// Используется с <c>FOR UPDATE SKIP LOCKED</c>: только один экземпляр
/// приложения может удерживать блокировку на сервис в данный момент.
/// Если инстанс-лидер падает, транзакция откатывается и блокировка освобождается.
/// </summary>
public class ServiceLeader : IEntity
{
    public Id Id { get; set; }

    /// <summary>Имя сервиса (например, "DeadlineCheckService").</summary>
    public string ServiceName { get; set; } = string.Empty;

    /// <summary>Время последнего обновления блокировки (heartbeat).</summary>
    public DateTime LockedAt { get; set; }

    /// <summary>Идентификатор инстанса, удерживающего блокировку.</summary>
    public string? LockedBy { get; set; }
}
