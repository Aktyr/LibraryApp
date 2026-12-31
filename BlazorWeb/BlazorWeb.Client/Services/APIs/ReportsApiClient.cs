using BlazorWeb.Client.Services.Interfaces;

namespace BlazorWeb.Client.Services.APIs;

public class ReportsApiClient(HttpClient http) : IReportsApiClient
{
    private const string BasePath = "/api/proxy/reports";

    public async Task<BookPopularityReportResponse> GetPopularBooksAsync(
        int? topCount = null, DateTime? fromDate = null, DateTime? toDate = null, CancellationToken ct = default)
    {
        var query = new List<string>();
        if (topCount.HasValue) query.Add($"topCount={topCount.Value}");
        if (fromDate.HasValue) query.Add($"fromDate={fromDate.Value:yyyy-MM-dd}");
        if (toDate.HasValue) query.Add($"toDate={toDate.Value:yyyy-MM-dd}");
        var queryString = query.Count > 0 ? "?" + string.Join("&", query) : "";

        return await http.GetFromJsonAsync<BookPopularityReportResponse>($"{BasePath}/popular-books{queryString}", ct)
               ?? new BookPopularityReportResponse("Error", "Empty response", []);
    }

    public async Task<UserActivityReportResponse> GetUserActivityAsync(
        bool onlyWithOverdue = false, bool onlyActive = false,
        DateTime? fromDate = null, DateTime? toDate = null,
        int? pageNumber = null, int? pageSize = null, string? sortBy = null, bool? sortDescending = null,
        CancellationToken ct = default)
    {
        var query = $"?onlyWithOverdue={onlyWithOverdue}&onlyActive={onlyActive}";
        if (fromDate.HasValue) query += $"&fromDate={fromDate.Value:yyyy-MM-dd}";
        if (toDate.HasValue) query += $"&toDate={toDate.Value:yyyy-MM-dd}";
        if (pageNumber.HasValue) query += $"&pageNumber={pageNumber.Value}";
        if (pageSize.HasValue) query += $"&pageSize={pageSize.Value}";
        if (!string.IsNullOrWhiteSpace(sortBy)) query += $"&sortBy={Uri.EscapeDataString(sortBy)}";
        if (sortDescending == true) query += "&sortDescending=true";

        return await http.GetFromJsonAsync<UserActivityReportResponse>(
                   $"{BasePath}/user-activity{query}", ct)
                ?? new UserActivityReportResponse("Error", "Empty response", [], 0);
    }

    public async Task<CurrentIssueReportResponse> GetCurrentIssuesAsync(CancellationToken ct = default)
        => await http.GetFromJsonAsync<CurrentIssueReportResponse>($"{BasePath}/current-issues", ct)
            ?? new CurrentIssueReportResponse("Error", "Empty response", []);

    public async Task<PenaltiesReportResponse> GetPenaltiesAsync(CancellationToken ct = default)
        => await http.GetFromJsonAsync<PenaltiesReportResponse>($"{BasePath}/penalties", ct)
            ?? new PenaltiesReportResponse("Error", "Empty response", []);
}
