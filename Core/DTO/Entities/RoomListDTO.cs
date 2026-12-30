namespace LibApp.Core.DTO.Entities;

/// <summary>
/// Лёгкое представление комнаты для списка: только агрегированные счётчики,
/// без загрузки коллекции RoomBook. Для просмотра книг в комнате используется
/// RoomProfile (отдельная страница с загрузкой одной комнаты).
/// </summary>
public record RoomListDTO
{
    public Guid Id { get; init; }
    public string Name { get; init; } = default!;
    public int TotalBooks { get; init; }
    public int BorrowedCount { get; init; }
    public int AvailableCount => TotalBooks - BorrowedCount;
}
