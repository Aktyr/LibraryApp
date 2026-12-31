namespace BlazorWeb.Api;

public static class AuditProxyEndpoints
{
    public static void MapAuditProxy(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/proxy/audit")
            .RequireAuthorization()
            .WithTags("Proxy");

        group.MapGet("/", GetAuditLogAsync);
    }

    private static Task<IResult> GetAuditLogAsync(
        DateTime? fromDate, DateTime? toDate, AuditActionType? actionType,
        Guid? userId, string? entityType, Guid? entityId, string? detailsFilter, string? query,
        int? pageNumber, int? pageSize, string? sortBy, bool? sortDescending,
        IHttpClientFactory httpFactory, CancellationToken ct)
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
        if (pageNumber.HasValue) q.Add($"pageNumber={pageNumber.Value}");
        if (pageSize.HasValue) q.Add($"pageSize={pageSize.Value}");
        if (!string.IsNullOrWhiteSpace(sortBy)) q.Add($"sortBy={Uri.EscapeDataString(sortBy)}");
        if (sortDescending == true) q.Add("sortDescending=true");

        var qs = q.Count > 0 ? "?" + string.Join("&", q) : "";
        return ProxyForwarder.ForwardAsync(httpFactory, HttpMethod.Get, $"/api/audit{qs}", null, ct);
    }
}