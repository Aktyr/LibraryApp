namespace LibApp.Core.Responses.Entities;

/// <summary>
/// Ответ со страницей доступных экземпляров. <see cref="TotalCount"/> — общее
/// количество совпадений по фильтрам, независимо от пагинации.
/// </summary>
public record AvailableRoomBookResponse(
    string Status,
    string Message,
    AvailableRoomBookDTO[] Data,
    int TotalCount = 0) : IGetResponse;
