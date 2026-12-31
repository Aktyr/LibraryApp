namespace BlazorWeb.Client.Services.Interfaces;

public interface IAuditApiClient
{
    Task<AuditLogResponse> GetAuditLogAsync(
        DateTime? fromDate = null,
        DateTime? toDate = null,
        AuditActionType? actionType = null,
        Guid? userId = null,
        string? entityType = null,
        Guid? entityId = null,
        string? detailsFilter = null,
        string? query = null,
        int pageNumber = 1,
        int pageSize = 50,
        string? sortBy = null,
        bool sortDescending = false,
        CancellationToken ct = default);
}