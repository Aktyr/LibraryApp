namespace LibApp.Core.Entities;

/// <summary>
/// Сообщение исходящей почты в outbox. Записывается в ту же транзакцию,
/// что и бизнес-действие (Approve/Issue/Reject), чтобы гарантировать доставку:
/// письмо не пропадёт, даже если SMTP временно недоступен.
/// <see cref="EmailOutboxWorker"/> забирает Pending-сообщения и отправляет их
/// через SMTP с экспоненциальным повтором и лимитом попыток.
/// </summary>
public class OutboxMessage : IEntity
{
    public Id Id { get; set; }

    /// <summary>Время создания в UTC.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>Время успешной обработки (отправки) в UTC. Null — не обработано.</summary>
    public DateTime? ProcessedAt { get; set; }

    /// <summary>Статус сообщения.</summary>
    public OutboxStatus Status { get; set; } = OutboxStatus.Pending;

    /// <summary>Адрес получателя.</summary>
    public string EmailTo { get; set; } = string.Empty;

    /// <summary>Тема письма (отрендеренная).</summary>
    public string Subject { get; set; } = string.Empty;

    /// <summary>Тело письма (отрендеренное, HTML или plain text).</summary>
    public string Body { get; set; } = string.Empty;

    /// <summary>Признак HTML-тела. Если true — IsBodyHtml = true при отправке.</summary>
    public bool IsHtml { get; set; }

    /// <summary>Количество уже сделанных попыток отправки.</summary>
    public int Attempts { get; set; }

    /// <summary>Максимальное количество попыток.</summary>
    public int MaxAttempts { get; set; } = 5;

    /// <summary>Текст ошибки последней неудачной попытки.</summary>
    public string? LastError { get; set; }

    /// <summary>Время следующей попытки (для экспоненциального бэкоффа). Null — можно отправить сразу.</summary>
    public DateTime? NextAttemptAt { get; set; }

    /// <summary>Тип письма для отладки и мониторинга (BorrowRequestApproved, BorrowConfirmation, Reject, Expired и т.п.).</summary>
    public string MessageType { get; set; } = string.Empty;
}
