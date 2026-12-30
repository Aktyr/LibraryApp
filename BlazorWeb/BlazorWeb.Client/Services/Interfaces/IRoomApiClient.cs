using LibApp.Core.Requests.Entities.Room;
using LibApp.Core.Responses.Entities;

namespace BlazorWeb.Client.Services.Interfaces;

public interface IRoomApiClient
{
    Task<RoomListResponse> GetAllRoomsAsync(GetAllRoomsRequest request, CancellationToken ct = default);
    Task<AvailableRoomBookResponse> GetAvailableRoomBooksAsync(GetAvailableRoomBooksRequest request, CancellationToken ct = default);
    Task<RoomResponse> GetRoomByIdAsync(Guid id, CancellationToken ct = default);
    Task<BasicCreateDeleteResponse> CreateRoomAsync(CreateRoomRequest request, CancellationToken ct = default);
    Task<BasicCreateDeleteResponse> UpdateRoomAsync(UpdateRoomRequest request, CancellationToken ct = default);
    Task<BasicCreateDeleteResponse> DeleteRoomAsync(Guid id, CancellationToken ct = default);
}