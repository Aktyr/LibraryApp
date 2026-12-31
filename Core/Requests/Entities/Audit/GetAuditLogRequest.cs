namespace LibApp.Core.Requests.Entities.Audit;

public class GetAuditLogRequest : IGetRequest
{
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public AuditActionType? ActionType { get; set; }
    public Guid? UserId { get; set; }
    public string? EntityType { get; set; }
    public Guid? EntityId { get; set; }
    public string? DetailsFilter { get; set; }

    /// <summary>Поиск по пользователю, сущности и деталям записи.</summary>
    public string? Query { get; set; }

    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 50;

    /// <summary>Поле сортировки: timestamp (по умолчанию), user, action, entity, entityId, details.</summary>
    public string? SortBy { get; set; }

    public bool SortDescending { get; set; }
}
