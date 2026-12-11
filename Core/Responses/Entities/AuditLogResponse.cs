namespace LibApp.Core.Responses.Entities;

/// <summary>
/// Ответ с журналом аудита. <see cref="TotalCount"/> — общее количество записей
/// по фильтрам; <c>Data</c> — текущая страница.
/// </summary>
public record AuditLogResponse(
    string Status,
    string Message,
    AuditLogDTO[] Data,
    int TotalCount = 0) : IGetResponse;
