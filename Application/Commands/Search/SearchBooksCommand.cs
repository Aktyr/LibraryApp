namespace LibApp.Application.Commands.Search;

public class SearchBooksCommand(IUnitOfWork unitOfWork)
    : IGetQuery<SearchBooksRequest, BookResponse>, ICommand
{
    public async Task<BookResponse> Execute(SearchBooksRequest request, CancellationToken ct)
    {
        var bookRepo = unitOfWork.GetRepository<Book>();

        // Защита от некорректных входных данных
        var pageNumber = request.PageNumber < 1 ? 1 : request.PageNumber;
        var pageSize = request.PageSize < 1 ? 20 : Math.Min(request.PageSize, 200);

        // Считаем TotalCount. 
        // GroupBy(1).Select(Count()) — это трюк, который EF Core транслирует в SQL "SELECT COUNT(*)".
        // Используем его, чтобы не выгружать все сущности в память ради подсчета.
        var countResult = await bookRepo.ExecuteQueryAsync(query =>
        {
            query = ApplyFilters(query, request);

            if (request.AvailableOnly)
                query = query.Where(b => b.RoomBook.Any(rb => rb.BookCount > rb.BorrowedCount));

            return query.GroupBy(b => 1).Select(g => g.Count());
        }, ct);

        var totalCount = countResult.FirstOrDefault();

        // Получаем только нужную страницу
        var raw = await bookRepo.ExecuteQueryAsync(query =>
        {
            query = ApplyFilters(query, request);

            if (request.AvailableOnly)
                query = query.Where(b => b.RoomBook.Any(rb => rb.BookCount > rb.BorrowedCount));

            query = ApplySort(query, request);

            // Применяем пагинацию строго после сортировки
            query = query.Skip((pageNumber - 1) * pageSize).Take(pageSize);

            return query.Select(b => new
            {
                b.Id,
                b.Title,
                b.Author,
                b.Year,
                b.Publisher,
                b.Genre,
                b.IsDiscarded,
                b.Description,
                Images = b.Images.OrderBy(i => i.SortOrder).Select(i => new
                {
                    i.Id,
                    i.BookId,
                    i.Url,
                    i.SortOrder,
                    i.IsMain
                }).ToList(),
                RoomBook = b.RoomBook.Select(rb => new
                {
                    rb.Id,
                    RoomId = rb.RoomId,
                    BookId = rb.BookId,
                    rb.BookCount,
                    rb.BorrowedCount,
                    rb.ReservedCount
                }).ToList()
            });
        }, ct);

        var dtos = raw.Select(x => new BookDTO
        {
            Id = x.Id.Value,
            Title = x.Title,
            Author = x.Author,
            Year = x.Year,
            Publisher = x.Publisher,
            Genre = x.Genre,
            RoomBook = x.RoomBook.Select(rb => new RoomBookDTO
            {
                Id = rb.Id.Value,
                RoomId = rb.RoomId.Value,
                BookId = rb.BookId.Value,
                BookCount = rb.BookCount,
                BorrowedCount = rb.BorrowedCount,
                ReservedCount = rb.ReservedCount
            }).ToList(),
            IsDiscarded = x.IsDiscarded,
            Description = x.Description,
            Images = x.Images.Select(i => new BookImageDTO
            {
                Id = i.Id.Value,
                BookId = i.BookId.Value,
                Url = i.Url,
                SortOrder = i.SortOrder,
                IsMain = i.IsMain
            }).ToList()
        }).ToArray();

        return new BookResponse("Ok", $"Found {dtos.Length} books. Total: {totalCount}.", dtos, totalCount);
    }

    private static IQueryable<Book> ApplyFilters(IQueryable<Book> query, SearchBooksRequest request)
    {
        if (!string.IsNullOrWhiteSpace(request.Query))
        {
            var q = request.Query.ToLower();
            query = query.Where(b =>
                b.Title.ToLower().Contains(q) ||
                b.Author.ToLower().Contains(q) ||
                b.Publisher.ToLower().Contains(q) ||
                b.Genre.ToLower().Contains(q));
        }

        if (!string.IsNullOrWhiteSpace(request.Title))
        {
            var t = request.Title.ToLower();
            query = query.Where(b => b.Title.ToLower().Contains(t));
        }

        if (!string.IsNullOrWhiteSpace(request.Author))
        {
            var a = request.Author.ToLower();
            query = query.Where(b => b.Author.ToLower().Contains(a));
        }

        if (!string.IsNullOrWhiteSpace(request.Genre))
        {
            var g = request.Genre.ToLower();
            query = query.Where(b => b.Genre.ToLower().Contains(g));
        }

        if (!string.IsNullOrWhiteSpace(request.Publisher))
        {
            var p = request.Publisher.ToLower();
            query = query.Where(b => b.Publisher.ToLower().Contains(p));
        }

        if (request.YearFrom.HasValue)
            query = query.Where(b => b.Year >= request.YearFrom.Value);

        if (request.YearTo.HasValue)
            query = query.Where(b => b.Year <= request.YearTo.Value);

        return query;
    }

    private static IQueryable<Book> ApplySort(IQueryable<Book> query, SearchBooksRequest request)
    {
        // Популярность сортируется через SQL SUM по навигации RoomBook.
        // EF транслирует collection.Sum() в COALESCE(SUM(...), 0) через LEFT JOIN,
        // что позволяет делать ORDER BY прямо в БД без материализации.
        if (string.Equals(request.SortBy, "popularity", StringComparison.OrdinalIgnoreCase))
        {
            return request.SortDescending
                ? query.OrderByDescending(b => b.RoomBook.Sum(rb => rb.BorrowedCount))
                : query.OrderBy(b => b.RoomBook.Sum(rb => rb.BorrowedCount));
        }

        return request.SortBy?.ToLower() switch
        {
            null or "" => query.OrderBy(b => b.Title),
            "title" => request.SortDescending ? query.OrderByDescending(b => b.Title) : query.OrderBy(b => b.Title),
            "author" => request.SortDescending ? query.OrderByDescending(b => b.Author) : query.OrderBy(b => b.Author),
            "year" => request.SortDescending ? query.OrderByDescending(b => b.Year) : query.OrderBy(b => b.Year),
            "publisher" => request.SortDescending ? query.OrderByDescending(b => b.Publisher) : query.OrderBy(b => b.Publisher),
            "genre" => request.SortDescending ? query.OrderByDescending(b => b.Genre) : query.OrderBy(b => b.Genre),
            _ => query.OrderBy(b => b.Title)
        };
    }
}