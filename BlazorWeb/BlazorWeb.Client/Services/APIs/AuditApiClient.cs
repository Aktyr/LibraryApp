namespace BlazorWeb.Client.Services.APIs;

public class AuditApiClient(HttpClient http) : IAuditApiClient
{
    private const string BasePath = "/api/proxy/audit";

    public async Task<AuditLogResponse> GetAuditLogAsync(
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
        CancellationToken ct = default)
    {
        var q = new List<string>();
        if (fromDate.HasValue) q.Add($"fromDate={fromDate.Value:yyyy-MM-dd}");
        if (toDate.HasValue) q.Add($"toDate={toDate.Value:yyyy-MM-dd}");
        if (actionType.HasValue) q.Add($"actionType={actionType.Value}");
        if (userId.HasValue) q.Add($"userId={userId.Value}");
        if (!string.IsNullOrWhiteSpace(entityType))
            q.Add($"entityType={Uri.EscapeDataString(entityType)}");
        if (entityId.HasValue) q.Add($"entityId={entityId.Value}");
        if (!string.IsNullOrWhiteSpace(detailsFilter))
            q.Add($"detailsFilter={Uri.EscapeDataString(detailsFilter)}");
        if (!string.IsNullOrWhiteSpace(query))
            q.Add($"query={Uri.EscapeDataString(query)}");
        q.Add($"pageNumber={pageNumber}");
        q.Add($"pageSize={pageSize}");
        if (!string.IsNullOrWhiteSpace(sortBy)) q.Add($"sortBy={Uri.EscapeDataString(sortBy)}");
        if (sortDescending) q.Add("sortDescending=true");

        var qs = "?" + string.Join("&", q);
        return await http.GetFromJsonAsync<AuditLogResponse>($"{BasePath}{qs}", ct)
               ?? new AuditLogResponse("Error", "Empty response", [], 0);
    }
}