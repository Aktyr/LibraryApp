using LibApp.Core.DTO.Entities;

namespace LibApp.Application.Interfaces;

public interface IRoomBookSynchronizationValidator
{
    Task<ValidationResponse> ValidateAsync(
        Room room,
        ICollection<CreateRoomBookDTO> createDtos,
        ICollection<UpdateRoomBookDTO> updateDtos,
        ICollection<RoomBook> existingRoomBooks,
        CancellationToken cancellationToken = default);
}