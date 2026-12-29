namespace LibApp.Application.Commands.Entities.Rooms;

/// <summary>
/// Страница экземпляров, доступных для выдачи в профиле читателя.
/// В отличие от <see cref="GetAllRoomsCommand"/> не поднимает комнаты и книги
/// в память: фильтр, сортировка и пагинация выполняются в БД, ответ содержит
/// только запрошенную страницу и общее количество.
/// </summary>
public class GetAvailableRoomBooksCommand(IUnitOfWork unitOfWork)
    : IGetQuery<GetAvailableRoomBooksRequest, AvailableRoomBookResponse>, ICommand
{
    private const int MaxPageSize = 200;

    public async Task<AvailableRoomBookResponse> Execute(
        GetAvailableRoomBooksRequest request, CancellationToken cancellationToken)
    {
        var pageNumber = request.PageNumber < 1 ? 1 : request.PageNumber;
        var pageSize = request.PageSize < 1 ? 20 : Math.Min(request.PageSize, MaxPageSize);

        var roomBookRepo = unitOfWork.GetRepository<RoomBook>();

        // Книги, которые читатель уже держит, повторно не предлагаем: так же
        // ведёт себя UI до перехода на серверную пагинацию.
        var takenTitles = await LoadTakenTitlesAsync(request.UserId, cancellationToken);

        var totalCount = (await roomBookRepo.ExecuteQueryAsync(
            query => ApplyFilters(query, request, takenTitles)
                .GroupBy(rb => 1)
                .Select(g => g.Count()),
            cancellationToken)).FirstOrDefault();

        var raw = await roomBookRepo.ExecuteQueryAsync(query =>
        {
            query = ApplyFilters(query, request, takenTitles);
            query = ApplySort(query, request);

            return query
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Select(rb => new
                {
                    RoomBookId = rb.Id,
                    BookTitle = rb.Book.Title,
                    BookAuthor = rb.Book.Author,
                    RoomName = rb.Room.Name,
                    Available = rb.BookCount - rb.BorrowedCount - rb.ReservedCount,
                    Total = rb.BookCount
                });
        }, cancellationToken);

        var dtos = raw.Select(x => new AvailableRoomBookDTO
        {
            RoomBookId = x.RoomBookId.Value,
            BookTitle = x.BookTitle,
            BookAuthor = x.BookAuthor,
            RoomName = x.RoomName,
            Available = x.Available,
            Total = x.Total
        }).ToArray();

        return new AvailableRoomBookResponse(
            "Ok",
            $"Found {dtos.Length} available book copies. Total: {totalCount}.",
            dtos,
            totalCount);
    }

    private async Task<string[]> LoadTakenTitlesAsync(Guid? userId, CancellationToken cancellationToken)
    {
        if (!userId.HasValue)
            return [];

        var userRoomBookRepo = unitOfWork.GetRepository<UserRoomBook>();
        var taken = await userRoomBookRepo.ExecuteQueryAsync(query => query
            .Where(urb => urb.UserId == new Id(userId.Value) && urb.ReturnDate == null)
            .Select(urb => urb.RoomBook.Book.Title)
            .Distinct(), cancellationToken);

        return taken.ToArray();
    }

    private static IQueryable<RoomBook> ApplyFilters(
        IQueryable<RoomBook> query, GetAvailableRoomBooksRequest request, string[] takenTitles)
    {
        // AvailableCount — вычисляемое свойство и в SQL не транслируется,
        // поэтому условие записано через поля: выдано и забронировано.
        query = query.Where(rb => rb.BookCount - rb.BorrowedCount - rb.ReservedCount > 0);

        if (takenTitles.Length > 0)
            query = query.Where(rb => !takenTitles.Contains(rb.Book.Title));

        if (!string.IsNullOrWhiteSpace(request.Query))
        {
            var q = request.Query.Trim().ToLower();
            query = query.Where(rb =>
                rb.Book.Title.ToLower().Contains(q) ||
                rb.Book.Author.ToLower().Contains(q));
        }

        return query;
    }

    private static IQueryable<RoomBook> ApplySort(
        IQueryable<RoomBook> query, GetAvailableRoomBooksRequest request)
    {
        var desc = request.SortDescending;

        var ordered = request.SortBy?.ToLowerInvariant() switch
        {
            "author" => desc
                ? query.OrderByDescending(rb => rb.Book.Author)
                : query.OrderBy(rb => rb.Book.Author),
            "room" => desc
                ? query.OrderByDescending(rb => rb.Room.Name)
                : query.OrderBy(rb => rb.Room.Name),
            "available" => desc
                ? query.OrderByDescending(rb => rb.BookCount - rb.BorrowedCount - rb.ReservedCount)
                : query.OrderBy(rb => rb.BookCount - rb.BorrowedCount - rb.ReservedCount),
            _ => desc
                ? query.OrderByDescending(rb => rb.Book.Title)
                : query.OrderBy(rb => rb.Book.Title)
        };

        // Вторичный ключ делает страницы устойчивыми при одинаковых значениях
        // основного поля: без него Skip/Take может дублировать строки между страницами.
        return ordered.ThenBy(rb => rb.Room.Name).ThenBy(rb => rb.Book.Author);
    }
}
