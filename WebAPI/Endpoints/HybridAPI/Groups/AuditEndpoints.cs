namespace WebAPI.Endpoints.HybridAPI.Groups;

[Tags("Audit")]
[Route("/api/audit")]
[EnumAuthorize(UserRole.Admin)]
public class AuditEndpoints : EndpointBase
{
    [HttpGet]
    public async Task<IResult> GetAuditLog(
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate,
        [FromQuery] AuditActionType? actionType,
        [FromQuery] Guid? userId,
        [FromQuery] string? entityType,
        [FromQuery] Guid? entityId,
        [FromQuery] string? detailsFilter,
        [FromQuery] string? query,
        [FromQuery] int? pageNumber,
        [FromQuery] int? pageSize,
        [FromQuery] string? sortBy,
        [FromQuery] bool? sortDescending,
        GetAuditLogCommand command,
        CancellationToken ct)
    {
        var request = new GetAuditLogRequest
        {
            FromDate = fromDate,
            ToDate = toDate,
            ActionType = actionType,
            UserId = userId,
            EntityType = entityType,
            EntityId = entityId,
            DetailsFilter = detailsFilter,
            Query = query,
            PageNumber = pageNumber ?? 1,
            PageSize = pageSize ?? 50,
            SortBy = sortBy,
            SortDescending = sortDescending ?? false
        };
        return Results.Ok(await command.Execute(request, ct));
    }
}