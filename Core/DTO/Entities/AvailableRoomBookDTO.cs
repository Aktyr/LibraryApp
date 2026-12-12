namespace LibApp.Core.DTO.Entities;

/// <summary>
/// Экземпляр из комнаты, доступный для выдачи: книга, комната и остаток.
/// <see cref="Available"/> уже учитывает выданные и забронированные экземпляры.
/// </summary>
public record AvailableRoomBookDTO(
    Guid RoomBookId,
    string BookTitle,
    string BookAuthor,
    string RoomName,
    int Available,
    int Total);
