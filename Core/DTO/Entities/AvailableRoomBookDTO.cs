namespace LibApp.Core.DTO.Entities;

/// <summary>
/// Экземпляр из комнаты, доступный для выдачи: книга, комната и остаток.
/// <see cref="Available"/> уже учитывает выданные и забронированные экземпляры.
/// </summary>
public record AvailableRoomBookDTO
{
    public Guid RoomBookId { get; init; }
    public string BookTitle { get; init; } = default!;
    public string BookAuthor { get; init; } = default!;
    public string RoomName { get; init; } = default!;
    public int Available { get; init; }
    public int Total { get; init; }
}
