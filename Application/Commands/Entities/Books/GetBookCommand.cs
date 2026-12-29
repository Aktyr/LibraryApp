namespace LibApp.Application.Commands.Entities.Books;

public class GetBookCommand(IUnitOfWork unitOfWork)
    : IGetQuery<GetBookRequest, BookResponse>, ICommand
{
    public async Task<BookResponse?> Execute(GetBookRequest request, CancellationToken cancellationToken)
    {
        var bookRepo = unitOfWork.GetRepository<Book>();

        // Проекция одним запросом: комнаты и обложки не поднимаются лениво,
        // название комнаты приходит вместе с экземпляром — профилю книги
        // больше не нужен отдельный запрос всех комнат.
        var rows = await bookRepo.ExecuteQueryAsync(query => query
            .Where(b => b.Id == request.Id)
            .Select(b => new
            {
                b.Id,
                b.Title,
                b.Author,
                b.Year,
                b.Publisher,
                b.Genre,
                b.Description,
                b.IsDiscarded,
                RoomBooks = b.RoomBook.Select(rb => new
                {
                    rb.Id,
                    rb.RoomId,
                    rb.BookId,
                    rb.BookCount,
                    rb.BorrowedCount,
                    rb.ReservedCount,
                    RoomName = rb.Room.Name
                }).ToList(),
                Images = b.Images.Select(i => new
                {
                    i.Id,
                    i.BookId,
                    i.Url,
                    i.SortOrder,
                    i.IsMain
                }).ToList()
            }), cancellationToken);

        var row = rows.FirstOrDefault();
        if (row is null) throw new BookNotFoundException();

        var roomBooks = row.RoomBooks
            .Select(rb => new RoomBookDTO
            {
                Id = rb.Id.Value,
                RoomId = rb.RoomId.Value,
                BookId = rb.BookId.Value,
                BookCount = rb.BookCount,
                BorrowedCount = rb.BorrowedCount,
                ReservedCount = rb.ReservedCount,
                RoomName = rb.RoomName
            })
            .ToList();

        var images = row.Images
            .Select(i => new BookImageDTO
            {
                Id = i.Id.Value,
                BookId = i.BookId.Value,
                Url = i.Url,
                SortOrder = i.SortOrder,
                IsMain = i.IsMain
            })
            .ToList();

        var dto = new BookDTO
        {
            Id = row.Id.Value,
            Title = row.Title,
            Author = row.Author,
            Year = row.Year,
            Publisher = row.Publisher,
            Genre = row.Genre,
            RoomBook = roomBooks,
            IsDiscarded = row.IsDiscarded,
            Description = row.Description,
            Images = images
        };

        return ResponseFactory.Single<Book, BookDTO, BookResponse>(dto);
    }
}
