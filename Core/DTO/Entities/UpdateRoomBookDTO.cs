namespace LibApp.Core.DTO.Entities;

/// <summary>
/// Данные для обновления существующей связи комната-книга.
/// Требуется Id записи RoomBook и новое количество книг.
/// </summary>
public record UpdateRoomBookDTO(
    Guid Id,
    int BookCount);
