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
            .Select(rb => new RoomBookDTO(
                rb.Id.Value,
                rb.RoomId.Value,
                rb.BookId.Value,
                rb.BookCount,
                rb.BorrowedCount,
                rb.ReservedCount)
            {
                RoomName = rb.RoomName
            })
            .ToList();

        var images = row.Images
            .Select(i => new BookImageDTO(i.Id.Value, i.BookId.Value, i.Url, i.SortOrder, i.IsMain))
            .ToList();

        var dto = new BookDTO(
            row.Id.Value,
            row.Title,
            row.Author,
            row.Year,
            row.Publisher,
            row.Genre,
            roomBooks,
            row.IsDiscarded,
            row.Description,
            images);

        return ResponseFactory.Single<Book, BookDTO, BookResponse>(dto);
    }
}
