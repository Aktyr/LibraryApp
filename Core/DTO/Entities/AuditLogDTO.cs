namespace LibApp.Core.DTO.Entities;

public record AuditLogDTO
{
    public Guid Id { get; init; }
    public DateTime Timestamp { get; init; }
    public Guid? UserId { get; init; }
    public string UserName { get; init; } = default!;
    public AuditActionType ActionType { get; init; }
    public string EntityType { get; init; } = default!;
    public Guid? EntityId { get; init; }
    public string? Details { get; init; }
}
