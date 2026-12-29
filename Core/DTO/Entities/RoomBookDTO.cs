namespace LibApp.Core.DTO.Entities;

public record RoomBookDTO
{
    public Guid Id { get; init; }
    public Guid RoomId { get; init; }
    public Guid BookId { get; init; }
    public int BookCount { get; init; }
    public int BorrowedCount { get; init; }
    public int ReservedCount { get; init; }

    /// <summary>
    /// Название комнаты. Заполняется только там, где комната загружена вместе
    /// с экземпляром (профиль книги); в списках может оставаться пустым.
    /// Нужно, чтобы профиль книги не запрашивал все комнаты отдельно.
    /// </summary>
    public string RoomName { get; init; } = "";

    public int AvailableCount => BookCount - BorrowedCount - ReservedCount;
}
