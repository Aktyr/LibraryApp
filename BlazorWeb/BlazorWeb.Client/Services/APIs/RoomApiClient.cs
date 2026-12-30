using BlazorWeb.Client.Resources;
using BlazorWeb.Client.Services.Interfaces;
using LibApp.Core.Requests.Entities.Room;
using LibApp.Core.Responses.Entities;
using Microsoft.Extensions.Localization;

namespace BlazorWeb.Client.Services.APIs;

public class RoomApiClient(HttpClient http, IStringLocalizer<SharedResources> localizer) : IRoomApiClient
{
    private readonly IStringLocalizer<SharedResources> localizer = localizer;
    private const string BasePath = "/api/proxy/rooms";

    public async Task<RoomListResponse> GetAllRoomsAsync(
        GetAllRoomsRequest request, CancellationToken ct = default)
    {
        var q = new List<string>();
        if (!string.IsNullOrWhiteSpace(request.Query))
            q.Add($"query={Uri.EscapeDataString(request.Query)}");
        q.Add($"pageNumber={request.PageNumber}");
        q.Add($"pageSize={request.PageSize}");

        return await http.GetFromJsonAsync<RoomListResponse>(
                $"{BasePath}?{string.Join("&", q)}", ct)
           ?? new RoomListResponse("Error", "Empty response", [], 0);
    }

    public async Task<AvailableRoomBookResponse> GetAvailableRoomBooksAsync(
        GetAvailableRoomBooksRequest request, CancellationToken ct = default)
    {
        var q = new List<string>();
        if (request.UserId.HasValue) q.Add($"userId={request.UserId.Value}");
        if (!string.IsNullOrWhiteSpace(request.Query)) q.Add($"query={Uri.EscapeDataString(request.Query)}");
        if (!string.IsNullOrWhiteSpace(request.SortBy)) q.Add($"sortBy={Uri.EscapeDataString(request.SortBy)}");
        if (request.SortDescending) q.Add("sortDescending=true");
        q.Add($"pageNumber={request.PageNumber}");
        q.Add($"pageSize={request.PageSize}");

        return await http.GetFromJsonAsync<AvailableRoomBookResponse>(
                   $"{BasePath}/available-books?{string.Join("&", q)}", ct)
               ?? new AvailableRoomBookResponse("Error", "Empty response", [], 0);
    }

    public async Task<RoomResponse> GetRoomByIdAsync(Guid id, CancellationToken ct = default)
        => await http.GetFromJsonAsync<RoomResponse>($"{BasePath}/{id}", ct)
           ?? new RoomResponse("Error", "Empty response", []);

    public async Task<BasicCreateDeleteResponse> CreateRoomAsync(CreateRoomRequest request, CancellationToken ct = default)
    {
        var resp = await http.PostAsJsonAsync(BasePath, request, ct);
        return await ReadAsync(resp, ct);
    }

    public async Task<BasicCreateDeleteResponse> UpdateRoomAsync(UpdateRoomRequest request, CancellationToken ct = default)
    {
        var resp = await http.PutAsJsonAsync(BasePath, request, ct);
        return await ReadAsync(resp, ct);
    }

    public async Task<BasicCreateDeleteResponse> DeleteRoomAsync(Guid id, CancellationToken ct = default)
    {
        var resp = await http.DeleteAsync($"{BasePath}/{id}", ct);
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
}