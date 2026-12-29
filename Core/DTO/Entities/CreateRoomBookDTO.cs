namespace LibApp.Core.DTO.Entities;

/// <summary>
/// Данные для создания новой связи комната-книга.
/// Id не требуется — генерируется на сервере.
/// </summary>
public record CreateRoomBookDTO(
    Guid BookId,
    int BookCount);
