namespace LibApp.Core.DTO.Entities;

public record RoomBookDTO(Guid Id,
                          Guid RoomId,
                          Guid BookId,
                          int BookCount,
                          int BorrowedCount = 0,
                          int ReservedCount = 0)
{
    public RoomBookDTO() : this(default, default, default, default, default, default) { }

    /// <summary>
    /// Название комнаты. Заполняется только там, где комната загружена вместе
    /// с экземпляром (профиль книги); в списках может оставаться пустым.
    /// Нужно, чтобы профиль книги не запрашивал все комнаты отдельно.
    /// </summary>
    public string RoomName { get; init; } = "";

    public int AvailableCount => BookCount - BorrowedCount - ReservedCount;
}