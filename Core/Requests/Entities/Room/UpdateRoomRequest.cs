using LibApp.Core.DTO.Entities;

namespace LibApp.Core.Requests.Entities.Room;

public class UpdateRoomRequest : IAddOrUpdateRequest
{
    public Id Id { get; set; } = null!;
    public string Name { get; set; } = string.Empty;

    /// <summary>Новые связи комната-книга для добавления.</summary>
    public ICollection<CreateRoomBookDTO> CreateRoomBookDTO { get; set; } = [];

    /// <summary>Существующие связи для обновления количества.</summary>
    public ICollection<UpdateRoomBookDTO> UpdateRoomBookDTO { get; set; } = [];
}