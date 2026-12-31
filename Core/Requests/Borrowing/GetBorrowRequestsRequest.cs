namespace LibApp.Core.Requests.Borrowing;

/// <summary>
/// Список заявок с фильтрами и пагинацией. Один request на два эндпоинта:
/// <c>/api/borrow-requests/my</c> для читателя (UserId подставляется из токена)
/// и <c>/api/borrow-requests</c> для библиотекаря (доступен полный набор фильтров).
/// </summary>
public class GetBorrowRequestsRequest : IGetRequest
{
    public Guid? UserId { get; set; }
    public Guid? RoomId { get; set; }
    public Guid? BookId { get; set; }
    public BorrowRequestStatus? Status { get; set; }

    /// <summary>
    /// Скрыть обработанные заявки (Rejected, Cancelled, Expired, Completed).
    /// Показывать только Pending и Approved.
    /// </summary>
    public bool HideProcessed { get; set; }

    /// <summary>Поиск по ФИО читателя.</summary>
    public string? UserQuery { get; set; }

    /// <summary>Поиск по названию книги.</summary>
    public string? BookQuery { get; set; }

    /// <summary>Поиск по автору книги.</summary>
    public string? AuthorQuery { get; set; }

    /// <summary>Поиск по названию/имени комнаты.</summary>
    public string? RoomQuery { get; set; }

    /// <summary>Поиск по ФИО обработавшего.</summary>
    public string? ProcessedByQuery { get; set; }

    /// <summary>Поиск по комментарию.</summary>
    public string? CommentQuery { get; set; }

    /// <summary>Нижняя граница ExpiresAt.</summary>
    public DateTime? ExpiresFrom { get; set; }

    /// <summary>Верхняя граница ExpiresAt.</summary>
    public DateTime? ExpiresTo { get; set; }

    /// <summary>Нижняя граница PickedUpAt.</summary>
    public DateTime? PickedUpFrom { get; set; }

    /// <summary>Верхняя граница PickedUpAt.</summary>
    public DateTime? PickedUpTo { get; set; }

    /// <summary>
    /// Общий поиск из панели DataGrid: совпадение по ФИО читателя
    /// или названию книги.
    /// </summary>
    public string? Query { get; set; }

    /// <summary>Нижняя граница CreatedAt. Если задана только дата — с 00:00:00 UTC.</summary>
    public DateTime? FromDate { get; set; }

    /// <summary>Верхняя граница CreatedAt. Дата трактуется как включительно до конца суток UTC.</summary>
    public DateTime? ToDate { get; set; }

    /// <summary>
    /// Поле сортировки: <c>created</c> (по умолчанию, новые сверху), <c>user</c>,
    /// <c>book</c>, <c>author</c>, <c>room</c>, <c>status</c>, <c>processed</c>,
    /// <c>expires</c>, <c>pickedUp</c>, <c>processedBy</c>, <c>comment</c>.
    /// </summary>
    public string? SortBy { get; set; }

    public bool SortDescending { get; set; }

    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}
