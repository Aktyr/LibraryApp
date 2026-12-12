namespace LibApp.Core.Requests.Entities.Room;

/// <summary>
/// Параметры страницы экземпляров, доступных для выдачи в профиле читателя.
/// Поиск, сортировка и пагинация выполняются в БД, ответ содержит одну страницу.
/// </summary>
public class GetAvailableRoomBooksRequest : IGetRequest
{
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 20;

    /// <summary>
    /// Читатель, для которого строится список. Его активные выдачи исключаются,
    /// чтобы не предлагать повторно уже выданные книги.
    /// </summary>
    public Guid? UserId { get; set; }

    /// <summary>Поиск по названию и автору книги.</summary>
    public string? Query { get; set; }

    /// <summary>Поле сортировки: title (по умолчанию), author, room, available.</summary>
    public string? SortBy { get; set; } = "title";

    public bool SortDescending { get; set; }
}
