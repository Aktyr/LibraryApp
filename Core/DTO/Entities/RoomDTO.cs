namespace LibApp.Core.DTO.Entities;

public record RoomDTO
{
    public Guid Id { get; init; }
    public string Name { get; init; } = default!;
    public ICollection<RoomBookDTO> RoomBook { get; init; } = default!;
}
