using LibApp.Core.DTO.Entities;

namespace LibApp.Application.Interfaces;

public interface IRoomBookSynchronizer
{
    Task SynchronizeAsync(
        Room room,
        ICollection<CreateRoomBookDTO> createDtos,
        ICollection<UpdateRoomBookDTO> updateDtos,
        CancellationToken cancellationToken = default);
}