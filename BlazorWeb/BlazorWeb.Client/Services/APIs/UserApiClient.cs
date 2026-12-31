using BlazorWeb.Client.Resources;
using Microsoft.Extensions.Localization;

namespace BlazorWeb.Client.Services.APIs;

public class UserApiClient(HttpClient http, IStringLocalizer<SharedResources> localizer) : IUserApiClient
{
    private readonly IStringLocalizer<SharedResources> localizer = localizer;
    private const string BasePath = "/api/proxy/users";

    public async Task<UserResponse> GetUsersPageAsync(GetUsersRequest request, CancellationToken ct = default)
    {
        var q = new List<string>
        {
            $"pageNumber={request.PageNumber}",
            $"pageSize={request.PageSize}"
        };
        if (!string.IsNullOrWhiteSpace(request.Query)) q.Add($"query={Uri.EscapeDataString(request.Query)}");
        if (request.Role.HasValue) q.Add($"role={request.Role.Value}");
        if (request.Status.HasValue) q.Add($"status={request.Status.Value}");
        if (!string.IsNullOrWhiteSpace(request.SortBy)) q.Add($"sortBy={Uri.EscapeDataString(request.SortBy)}");
        if (request.SortDescending) q.Add("sortDescending=true");
        if (request.NearestReturn.HasValue) q.Add($"nearestReturn={request.NearestReturn.Value}");
        if (!string.IsNullOrWhiteSpace(request.NearestReturnOperator)) q.Add($"nearestReturnOperator={Uri.EscapeDataString(request.NearestReturnOperator)}");

        var qs = "?" + string.Join("&", q);
        return await http.GetFromJsonAsync<UserResponse>($"{BasePath}{qs}", ct)
               ?? new UserResponse("Error", "Empty response", [], 0);
    }

    public async Task<UserResponse> GetUserByIdAsync(Guid id, CancellationToken ct = default)
        => await http.GetFromJsonAsync<UserResponse>($"{BasePath}/{id}", ct)
           ?? new UserResponse("Error", "Empty response", []);

    public async Task<BorrowResponse> GetUserBooksAsync(Guid id, CancellationToken ct = default)
        => await http.GetFromJsonAsync<BorrowResponse>($"{BasePath}/{id}/books", ct)
           ?? new BorrowResponse("Error", "Empty response", []);

    public async Task<BasicCreateDeleteResponse> CreateUserAsync(CreateUserRequest request, CancellationToken ct = default)
    {
        var resp = await http.PostAsJsonAsync(BasePath, request, ct);
        return await ReadAsync(resp, ct);
    }

    public async Task<BasicCreateDeleteResponse> UpdateUserAsync(UpdateUserRequest request, CancellationToken ct = default)
    {
        var resp = await http.PutAsJsonAsync(BasePath, request, ct);
        return await ReadAsync(resp, ct);
    }

    public async Task<BasicCreateDeleteResponse> DeleteUserAsync(Guid id, CancellationToken ct = default)
    {
        var resp = await http.DeleteAsync($"{BasePath}/{id}", ct);
        return await ReadAsync(resp, ct);
    }

    public async Task<UserResponse> GetDeletedUsersAsync(CancellationToken ct = default)
        => await http.GetFromJsonAsync<UserResponse>($"{BasePath}/deleted", ct)
            ?? new UserResponse("Error", "Empty response", []);

    public async Task<BasicCreateDeleteResponse> RestoreUserAsync(Guid id, CancellationToken ct = default)
    {
        var resp = await http.PostAsync($"{BasePath}/{id}/restore", null, ct);
        return await ReadAsync(resp, ct);
    }

    public async Task<BasicCreateDeleteResponse> AnonymizeUserAsync(Guid id, CancellationToken ct = default)
    {
        var resp = await http.PostAsync($"{BasePath}/{id}/anonymize", null, ct);
        return await ReadAsync(resp, ct);
    }

    private async Task<BasicCreateDeleteResponse> ReadAsync(
        HttpResponseMessage resp, CancellationToken ct)
    {
        if (!resp.IsSuccessStatusCode)
            throw await ApiErrorParser.ParseAsync(resp, ct, localizer);

        return await resp.Content.ReadFromJsonAsync<BasicCreateDeleteResponse>(ct)
               ?? new BasicCreateDeleteResponse("Error", "Empty response");
    }
    public async Task<BasicCreateDeleteResponse> ChangeStatusAsync(Guid id, LibApp.Core.Enums.SubscriptionStatus newStatus, CancellationToken ct = default)
    {
        var req = new ChangeSubscriptionStatusRequest { NewStatus = newStatus };
        var resp = await http.PutAsJsonAsync($"{BasePath}/{id}/status", req, ct);
        return await ReadAsync(resp, ct);
    }
    public async Task<UserResponse> GetMeAsync(CancellationToken ct = default)
    => await http.GetFromJsonAsync<UserResponse>($"{BasePath}/my-profile", ct)
       ?? new UserResponse("Error", "Empty response", []);

    public async Task<BorrowResponse> GetMyBooksAsync(CancellationToken ct = default)
        => await http.GetFromJsonAsync<BorrowResponse>($"{BasePath}/my-profile/books", ct)
           ?? new BorrowResponse("Error", "Empty response", []);

    public async Task<BasicCreateDeleteResponse> DeleteMyProfileAsync(CancellationToken ct = default)
    {
        var resp = await http.DeleteAsync($"{BasePath}/my-profile", ct);
        return await ReadAsync(resp, ct);
    }
}