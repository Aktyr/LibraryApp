namespace LibApp.Application.Commands.Entities.BorrowRequests;

/// <summary>
/// Чтение заявок. Единая команда для библиотекаря и читателя: видимость ограничивается
/// эндпоинтом (<c>/my</c> подставляет UserId из токена, общий роут закрыт ролью).
/// Команда не проверяет роль — это ответственность маршрута, как в GetUserRoomBooksCommand.
/// Поиск, сортировка и пагинация выполняются в БД, в память попадает только страница.
/// </summary>
public class GetBorrowRequestsCommand(IUnitOfWork unitOfWork)
    : IGetQuery<GetBorrowRequestsRequest, BorrowRequestResponse>, ICommand
{
    private const int MaxPageSize = 200;

    public async Task<BorrowRequestResponse> Execute(
        GetBorrowRequestsRequest request, CancellationToken cancellationToken)
    {
        var pageNumber = request.PageNumber < 1 ? 1 : request.PageNumber;
        var pageSize = request.PageSize < 1 ? 20 : Math.Min(request.PageSize, MaxPageSize);

        var repo = unitOfWork.GetRepository<BorrowRequest>();

        // GroupBy(1).Select(Count()) — трюк из SearchBooksCommand: EF транслирует в SQL COUNT(*)
        // без материализации строк. Иначе пришлось бы поднимать все заявки в память ради счётчика.
        var totalCount = (await repo.ExecuteQueryAsync(
            query => ApplyFilters(query, request)
                .GroupBy(br => 1)
                .Select(g => g.Count()),
            cancellationToken)).FirstOrDefault();

        // Проекция только нужных полей: сам BorrowRequest с навигациями тянуть незачем.
        // FullName как computed-property в SQL не транслируется — склеиваем в памяти.
        var raw = await repo.ExecuteQueryAsync(query =>
        {
            query = ApplyFilters(query, request);
            query = ApplySort(query, request);

            return query
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Select(br => new
                {
                    br.Id,
                    br.UserId,
                    UserLastName = br.User.LastName,
                    UserFirstName = br.User.FirstName,
                    UserMiddleName = br.User.MiddleName,
                    br.RoomBookId,
                    BookTitle = br.RoomBook.Book.Title,
                    BookAuthor = br.RoomBook.Book.Author,
                    RoomName = br.RoomBook.Room.Name,
                    br.Status,
                    br.CreatedAt,
                    br.ProcessedAt,
                    br.ProcessedByUserId,
                    ProcessedByLastName = br.ProcessedByUser != null ? br.ProcessedByUser.LastName : null,
                    ProcessedByFirstName = br.ProcessedByUser != null ? br.ProcessedByUser.FirstName : null,
                    ProcessedByMiddleName = br.ProcessedByUser != null ? br.ProcessedByUser.MiddleName : null,
                    br.ExpiresAt,
                    br.PickedUpAt,
                    br.Comment
                });
        }, cancellationToken);

        var dtos = raw.Select(x => new BorrowRequestDTO
        {
            Id = x.Id.Value,
            UserId = x.UserId.Value,
            UserFullName = JoinName(x.UserLastName, x.UserFirstName, x.UserMiddleName),
            RoomBookId = x.RoomBookId.Value,
            BookTitle = x.BookTitle,
            BookAuthor = x.BookAuthor,
            RoomName = x.RoomName,
            Status = x.Status,
            CreatedAt = x.CreatedAt,
            ProcessedAt = x.ProcessedAt,
            ProcessedByUserId = x.ProcessedByUserId?.Value,
            ProcessedByFullName = x.ProcessedByLastName is null
                ? null
                : JoinName(x.ProcessedByLastName, x.ProcessedByFirstName, x.ProcessedByMiddleName),
            ExpiresAt = x.ExpiresAt,
            PickedUpAt = x.PickedUpAt,
            Comment = x.Comment
        }).ToArray();

        // Response напрямую, не через ResponseFactory.Found: TotalCount — общее количество,
        // а не размер страницы. ResponseFactory подставил бы data.Length, что при пагинации неверно.
        return ResponseFactory.List<BorrowRequest, BorrowRequestDTO, BorrowRequestResponse>(
            dtos, totalCount);
    }

    private static string JoinName(string lastName, string firstName, string? middleName)
        => $"{lastName} {firstName} {middleName}".Trim();

    private static IQueryable<BorrowRequest> ApplyFilters(
        IQueryable<BorrowRequest> query, GetBorrowRequestsRequest request)
    {
        if (request.UserId.HasValue)
        {
            var userId = new Id(request.UserId.Value);
            query = query.Where(br => br.UserId == userId);
        }

        if (request.RoomId.HasValue)
        {
            var roomId = new Id(request.RoomId.Value);
            query = query.Where(br => br.RoomBook.RoomId == roomId);
        }

        if (request.BookId.HasValue)
        {
            var bookId = new Id(request.BookId.Value);
            query = query.Where(br => br.RoomBook.BookId == bookId);
        }

        if (request.Status.HasValue)
        {
            var status = request.Status.Value;
            query = query.Where(br => br.Status == status);
        }

        if (request.HideProcessed)
        {
            query = query.Where(br => br.Status == BorrowRequestStatus.Pending
                                  || br.Status == BorrowRequestStatus.Approved);
        }

        if (!string.IsNullOrWhiteSpace(request.UserQuery))
        {
            var q = request.UserQuery.ToLower();
            query = query.Where(br =>
                br.User.LastName.ToLower().Contains(q) ||
                br.User.FirstName.ToLower().Contains(q) ||
                br.User.MiddleName.ToLower().Contains(q));
        }

        if (!string.IsNullOrWhiteSpace(request.BookQuery))
        {
            var q = request.BookQuery.ToLower();
            query = query.Where(br =>
                br.RoomBook.Book.Title.ToLower().Contains(q) ||
                br.RoomBook.Book.Author.ToLower().Contains(q));
        }

        if (!string.IsNullOrWhiteSpace(request.AuthorQuery))
        {
            var q = request.AuthorQuery.ToLower();
            query = query.Where(br => br.RoomBook.Book.Author.ToLower().Contains(q));
        }

        if (!string.IsNullOrWhiteSpace(request.RoomQuery))
        {
            var q = request.RoomQuery.ToLower();
            query = query.Where(br => br.RoomBook.Room.Name.ToLower().Contains(q));
        }

        if (!string.IsNullOrWhiteSpace(request.ProcessedByQuery))
        {
            var q = request.ProcessedByQuery.ToLower();
            query = query.Where(br =>
                br.ProcessedByUser != null &&
                (br.ProcessedByUser.LastName.ToLower().Contains(q) ||
                 br.ProcessedByUser.FirstName.ToLower().Contains(q) ||
                 (br.ProcessedByUser.MiddleName != null && br.ProcessedByUser.MiddleName.ToLower().Contains(q))));
        }

        if (!string.IsNullOrWhiteSpace(request.CommentQuery))
        {
            var q = request.CommentQuery.ToLower();
            query = query.Where(br => br.Comment != null && br.Comment.ToLower().Contains(q));
        }

        if (request.ExpiresFrom.HasValue)
        {
            var from = DateTime.SpecifyKind(request.ExpiresFrom.Value, DateTimeKind.Utc);
            query = query.Where(br => br.ExpiresAt.HasValue && br.ExpiresAt.Value >= from);
        }

        if (request.ExpiresTo.HasValue)
        {
            var to = DateTime.SpecifyKind(request.ExpiresTo.Value, DateTimeKind.Utc).AddDays(1).AddTicks(-1);
            query = query.Where(br => br.ExpiresAt.HasValue && br.ExpiresAt.Value <= to);
        }

        if (request.PickedUpFrom.HasValue)
        {
            var from = DateTime.SpecifyKind(request.PickedUpFrom.Value, DateTimeKind.Utc);
            query = query.Where(br => br.PickedUpAt.HasValue && br.PickedUpAt.Value >= from);
        }

        if (request.PickedUpTo.HasValue)
        {
            var to = DateTime.SpecifyKind(request.PickedUpTo.Value, DateTimeKind.Utc).AddDays(1).AddTicks(-1);
            query = query.Where(br => br.PickedUpAt.HasValue && br.PickedUpAt.Value <= to);
        }

        // Общий поиск DataGrid: читатель или книга, чтобы одна строка поиска
        // покрывала оба сценария библиотекаря.
        if (!string.IsNullOrWhiteSpace(request.Query))
        {
            var q = request.Query.Trim().ToLower();
            query = query.Where(br =>
                br.User.LastName.ToLower().Contains(q) ||
                br.User.FirstName.ToLower().Contains(q) ||
                br.User.MiddleName.ToLower().Contains(q) ||
                br.RoomBook.Book.Title.ToLower().Contains(q));
        }

        if (request.FromDate.HasValue)
        {
            var from = DateTime.SpecifyKind(request.FromDate.Value, DateTimeKind.Utc);
            query = query.Where(br => br.CreatedAt >= from);
        }

        if (request.ToDate.HasValue)
        {
            // Включаем весь день: +1 день − 1 тик. Тот же приём, что в GetAuditLogCommand
            // и GetDiscardedBooksCommand. Npgsql ругается на Unspecified Kind без SpecifyKind.
            var to = DateTime.SpecifyKind(request.ToDate.Value, DateTimeKind.Utc)
                .AddDays(1).AddTicks(-1);
            query = query.Where(br => br.CreatedAt <= to);
        }

        return query;
    }

    private static IQueryable<BorrowRequest> ApplySort(
        IQueryable<BorrowRequest> query, GetBorrowRequestsRequest request)
    {
        var desc = request.SortDescending;

        var ordered = request.SortBy?.ToLowerInvariant() switch
        {
            "user" => desc
                ? query.OrderByDescending(br => br.User.LastName).ThenByDescending(br => br.User.FirstName)
                : query.OrderBy(br => br.User.LastName).ThenBy(br => br.User.FirstName),
            "book" => desc
                ? query.OrderByDescending(br => br.RoomBook.Book.Title)
                : query.OrderBy(br => br.RoomBook.Book.Title),
            "author" => desc
                ? query.OrderByDescending(br => br.RoomBook.Book.Author)
                : query.OrderBy(br => br.RoomBook.Book.Author),
            "room" => desc
                ? query.OrderByDescending(br => br.RoomBook.Room.Name)
                : query.OrderBy(br => br.RoomBook.Room.Name),
            "status" => desc
                ? query.OrderByDescending(br => br.Status)
                : query.OrderBy(br => br.Status),
            "expires" => desc
                ? query.OrderByDescending(br => br.ExpiresAt)
                : query.OrderBy(br => br.ExpiresAt),
            "processed" => desc
                ? query.OrderByDescending(br => br.ProcessedAt)
                : query.OrderBy(br => br.ProcessedAt),
            "pickedUp" => desc
                ? query.OrderByDescending(br => br.PickedUpAt)
                : query.OrderBy(br => br.PickedUpAt),
            "processedBy" => desc
                ? query.OrderByDescending(br => br.ProcessedByUser != null ? br.ProcessedByUser.LastName : null)
                : query.OrderBy(br => br.ProcessedByUser != null ? br.ProcessedByUser.LastName : null),
            "comment" => desc
                ? query.OrderByDescending(br => br.Comment)
                : query.OrderBy(br => br.Comment),
            "created" => desc
                ? query.OrderByDescending(br => br.CreatedAt)
                : query.OrderBy(br => br.CreatedAt),
            // Без SortBy сохраняем прежнее поведение API: новые заявки сверху.
            _ => query.OrderByDescending(br => br.CreatedAt)
        };

        // Вторичный ключ стабилизирует страницы при одинаковых значениях основного поля.
        return ordered.ThenBy(br => br.Id);
    }
}
