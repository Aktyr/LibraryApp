namespace LibApp.Core.Enums;

/// <summary>Статус сообщения исходящей почты в outbox.</summary>
public enum OutboxStatus
{
    /// <summary>Ожидает отправки.</summary>
    Pending,
    /// <summary>Успешно отправлено.</summary>
    Sent,
    /// <summary>Превышен лимит попыток, отправка не удалась.</summary>
    Failed
}
