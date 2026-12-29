namespace LibApp.Core.DTO.Entities;

public record UserRoomBookDTO
{
    public Guid Id { get; init; }
    public DateTime Borrow { get; init; }
    public DateTime? Deadline { get; init; }
    public Guid UserId { get; init; }
    public Guid RoomBookId { get; init; }
}
