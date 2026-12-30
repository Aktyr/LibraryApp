namespace BlazorWeb.Api;

public static class RoomsProxyEndpoints
{
    public static void MapRoomsProxy(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/proxy/rooms")
            .RequireAuthorization()
            .WithTags("Proxy");

        group.MapGet("/", GetAllAsync);
        group.MapGet("/available-books", GetAvailableBooksAsync);
        group.MapGet("/{id:guid}", GetByIdAsync);
        group.MapPost("/", CreateAsync);
        group.MapPut("/", UpdateAsync);
        group.MapDelete("/{id:guid}", DeleteAsync);
    }

    private static Task<IResult> GetAllAsync(
        string? query,
        int? pageNumber,
        int? pageSize,
        IHttpClientFactory httpFactory, CancellationToken ct)
    {
        var qs = new List<string>();
        if (!string.IsNullOrWhiteSpace(query))
            qs.Add($"query={Uri.EscapeDataString(query)}");
        if (pageNumber.HasValue) qs.Add($"pageNumber={pageNumber.Value}");
        if (pageSize.HasValue) qs.Add($"pageSize={pageSize.Value}");

        var qsStr = qs.Count > 0 ? "?" + string.Join("&", qs) : "";
        return ProxyForwarder.ForwardAsync(httpFactory, HttpMethod.Get,
            $"/api/rooms{qsStr}", null, ct);
    }

    private static Task<IResult> GetAvailableBooksAsync(
        Guid? userId,
        string? query,
        string? sortBy,
        bool? sortDescending,
        int? pageNumber,
        int? pageSize,
        IHttpClientFactory httpFactory,
        CancellationToken ct)
    {
        var q = new List<string>();
        if (userId.HasValue) q.Add($"userId={userId.Value}");
        if (!string.IsNullOrWhiteSpace(query)) q.Add($"query={Uri.EscapeDataString(query)}");
        if (!string.IsNullOrWhiteSpace(sortBy)) q.Add($"sortBy={Uri.EscapeDataString(sortBy)}");
        if (sortDescending == true) q.Add("sortDescending=true");
        if (pageNumber.HasValue) q.Add($"pageNumber={pageNumber.Value}");
        if (pageSize.HasValue) q.Add($"pageSize={pageSize.Value}");

        var qs = q.Count > 0 ? "?" + string.Join("&", q) : "";
        return ProxyForwarder.ForwardAsync(
            httpFactory, HttpMethod.Get, $"/api/rooms/available-books{qs}", null, ct);
    }

    private static Task<IResult> GetByIdAsync(
        Guid id, IHttpClientFactory httpFactory, CancellationToken ct)
        => ProxyForwarder.ForwardAsync(httpFactory, HttpMethod.Get, $"/api/rooms/{id}", null, ct);

    private static Task<IResult> CreateAsync(
        CreateRoomRequest request, IHttpClientFactory httpFactory, CancellationToken ct)
        => ProxyForwarder.ForwardAsync(httpFactory, HttpMethod.Post, "/api/rooms", request, ct);

    private static Task<IResult> UpdateAsync(
        UpdateRoomRequest request, IHttpClientFactory httpFactory, CancellationToken ct)
        => ProxyForwarder.ForwardAsync(httpFactory, HttpMethod.Put, "/api/rooms", request, ct);

    private static Task<IResult> DeleteAsync(
        Guid id, IHttpClientFactory httpFactory, CancellationToken ct)
        => ProxyForwarder.ForwardAsync(httpFactory, HttpMethod.Delete, $"/api/rooms/{id}", null, ct);
}