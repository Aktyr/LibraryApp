using BlazorWeb.Client.Resources;
using Microsoft.Extensions.Localization;

namespace BlazorWeb.Client.Services.APIs;

public class BorrowRequestApiClient(HttpClient http, IStringLocalizer<SharedResources> localizer) : IBorrowRequestApiClient
{
    private readonly IStringLocalizer<SharedResources> localizer = localizer;
    private const string BasePath = "/api/proxy/borrow-requests";

    public async Task<BasicCreateDeleteResponse> CreateAsync(
        CreateBorrowRequest request, CancellationToken ct = default)
    {
        var resp = await http.PostAsJsonAsync(BasePath, request, ct);
        return await ReadAsync(resp, ct);
    }

    // /my не принимает userId в query — сервер берёт его из JWT.
    // Поэтому BuildQuery с includeUserId: false.
    public async Task<BorrowRequestResponse> GetMyAsync(
        GetBorrowRequestsRequest request, CancellationToken ct = default)
    {
        var qs = BuildQuery(request, includeUserId: false);
        return await http.GetFromJsonAsync<BorrowRequestResponse>($"{BasePath}/my{qs}", ct)
               ?? new BorrowRequestResponse("Error", "Empty response", []);
    }

    public async Task<BorrowRequestResponse> GetAllAsync(
        GetBorrowRequestsRequest request, CancellationToken ct = default)
    {
        var qs = BuildQuery(request, includeUserId: true);
        return await http.GetFromJsonAsync<BorrowRequestResponse>($"{BasePath}{qs}", ct)
               ?? new BorrowRequestResponse("Error", "Empty response", []);
    }

    // id передаётся только в route: сервер перезаписывает request.BorrowRequestId из id.
    // В теле — только специфичные для действия поля, чтобы клиент не мог подменить цель.
    public async Task<BasicCreateDeleteResponse> ApproveAsync(
        Guid borrowRequestId, ApproveBorrowRequest request, CancellationToken ct = default)
    {
        var resp = await http.PostAsJsonAsync(
            $"{BasePath}/{borrowRequestId}/approve", request, ct);
        return await ReadAsync(resp, ct);
    }

    public async Task<BasicCreateDeleteResponse> RejectAsync(
        Guid borrowRequestId, RejectBorrowRequest request, CancellationToken ct = default)
    {
        var resp = await http.PostAsJsonAsync(
            $"{BasePath}/{borrowRequestId}/reject", request, ct);
        return await ReadAsync(resp, ct);
    }

    public async Task<BasicCreateDeleteResponse> IssueAsync(
        Guid borrowRequestId, IssueBorrowRequest request, CancellationToken ct = default)
    {
        var resp = await http.PostAsJsonAsync(
            $"{BasePath}/{borrowRequestId}/issue", request, ct);
        return await ReadAsync(resp, ct);
    }

    public async Task<BasicCreateDeleteResponse> CancelAsync(
    Guid borrowRequestId, CancelBorrowRequest request, CancellationToken ct = default)
    {
        var resp = await http.PostAsJsonAsync(
            $"{BasePath}/{borrowRequestId}/cancel", request, ct);
        return await ReadAsync(resp, ct);
    }

    public async Task<int> GetCountByStatusAsync(BorrowRequestStatus status, CancellationToken ct = default)
    {
        var request = new GetBorrowRequestsRequest
        {
            Status = status,
            PageNumber = 1,
            PageSize = 1
        };
        var qs = BuildQuery(request, includeUserId: false);
        var resp = await http.GetFromJsonAsync<BorrowRequestResponse>($"{BasePath}{qs}", ct);
        return resp?.TotalCount ?? 0;
    }

    public async Task<int> GetMyCountByStatusAsync(BorrowRequestStatus status, CancellationToken ct = default)
    {
        var request = new GetBorrowRequestsRequest
        {
            Status = status,
            PageNumber = 1,
            PageSize = 1
        };
        var qs = BuildQuery(request, includeUserId: false);
        var resp = await http.GetFromJsonAsync<BorrowRequestResponse>($"{BasePath}/my{qs}", ct);
        return resp?.TotalCount ?? 0;
    }

    private async Task<BasicCreateDeleteResponse> ReadAsync(
        HttpResponseMessage resp, CancellationToken ct)
    {
        if (!resp.IsSuccessStatusCode)
            throw await ApiErrorParser.ParseAsync(resp, ct, localizer);

        return await resp.Content.ReadFromJsonAsync<BasicCreateDeleteResponse>(ct)
               ?? new BasicCreateDeleteResponse("Error", "Empty response");
    }

    private static string BuildQuery(GetBorrowRequestsRequest request, bool includeUserId)
    {
        var q = new List<string>();
        if (includeUserId && request.UserId.HasValue)
            q.Add($"userId={request.UserId.Value}");
        if (request.RoomId.HasValue)
            q.Add($"roomId={request.RoomId.Value}");
        if (request.BookId.HasValue)
            q.Add($"bookId={request.BookId.Value}");
        if (request.Status.HasValue)
            q.Add($"status={request.Status.Value}");
        if (request.HideProcessed)
            q.Add("hideProcessed=true");
        if (!string.IsNullOrWhiteSpace(request.UserQuery))
            q.Add($"userQuery={Uri.EscapeDataString(request.UserQuery)}");
        if (!string.IsNullOrWhiteSpace(request.BookQuery))
            q.Add($"bookQuery={Uri.EscapeDataString(request.BookQuery)}");
        if (!string.IsNullOrWhiteSpace(request.AuthorQuery))
            q.Add($"authorQuery={Uri.EscapeDataString(request.AuthorQuery)}");
        if (!string.IsNullOrWhiteSpace(request.RoomQuery))
            q.Add($"roomQuery={Uri.EscapeDataString(request.RoomQuery)}");
        if (!string.IsNullOrWhiteSpace(request.ProcessedByQuery))
            q.Add($"processedByQuery={Uri.EscapeDataString(request.ProcessedByQuery)}");
        if (!string.IsNullOrWhiteSpace(request.CommentQuery))
            q.Add($"commentQuery={Uri.EscapeDataString(request.CommentQuery)}");
        if (request.ExpiresFrom.HasValue)
            q.Add($"expiresFrom={request.ExpiresFrom.Value:yyyy-MM-dd}");
        if (request.ExpiresTo.HasValue)
            q.Add($"expiresTo={request.ExpiresTo.Value:yyyy-MM-dd}");
        if (request.PickedUpFrom.HasValue)
            q.Add($"pickedUpFrom={request.PickedUpFrom.Value:yyyy-MM-dd}");
        if (request.PickedUpTo.HasValue)
            q.Add($"pickedUpTo={request.PickedUpTo.Value:yyyy-MM-dd}");
        if (!string.IsNullOrWhiteSpace(request.Query))
            q.Add($"query={Uri.EscapeDataString(request.Query)}");
        if (request.FromDate.HasValue)
            q.Add($"fromDate={request.FromDate.Value:yyyy-MM-dd}");
        if (request.ToDate.HasValue)
            q.Add($"toDate={request.ToDate.Value:yyyy-MM-dd}");
        if (!string.IsNullOrWhiteSpace(request.SortBy))
            q.Add($"sortBy={Uri.EscapeDataString(request.SortBy)}");
        if (request.SortDescending)
            q.Add("sortDescending=true");
        if (request.PageNumber > 0)
            q.Add($"pageNumber={request.PageNumber}");
        if (request.PageSize > 0)
            q.Add($"pageSize={request.PageSize}");
        return q.Count > 0 ? "?" + string.Join("&", q) : "";
    }
}