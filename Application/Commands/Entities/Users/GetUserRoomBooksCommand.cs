namespace LibApp.Application.Commands.Entities.Users;

/// <summary>
/// Выдачи читателя для профиля и истории. Данные собираются <c>Select</c>-проекцией:
/// книга, комната и признак оплаты штрафа приходят одним запросом, без Include
/// и ленивой подгрузки навигаций.
/// </summary>
public class GetUserRoomBooksCommand(
    IUnitOfWork unitOfWork,
    PenaltyCalculatorService penaltyCalculator)
    : IGetQuery<GetUserBooksRequest, BorrowResponse>, ICommand
{
    public async Task<BorrowResponse> Execute(GetUserBooksRequest request, CancellationToken cancellationToken)
    {
        var userRoomBookRepo = unitOfWork.GetRepository<UserRoomBook>();
        var userId = new Id(request.UserId);

        // Наличие оплаты штрафа считается в SQL (EXISTS), поэтому тянуть
        // всю коллекцию PenaltyPayments в память больше не нужно.
        var rows = await userRoomBookRepo.ExecuteQueryAsync(query => query
            .Where(urb => urb.UserId == userId)
            .Select(urb => new
            {
                urb.Id,
                urb.RoomBook.BookId,
                BookTitle = urb.RoomBook.Book.Title,
                BookAuthor = urb.RoomBook.Book.Author,
                RoomName = urb.RoomBook.Room.Name,
                urb.BorrowDate,
                urb.Deadline,
                urb.ReturnDate,
                urb.Penalty,
                urb.TotalExtendedDays,
                HasPenaltyPayment = urb.PenaltyPayments.Any()
            }), cancellationToken);

        var bookDTOs = rows
            // Штраф по невозвращённой книге в БД ещё не зафиксирован —
            // считаем его на лету, как раньше делал конвертер.
            .Select(urb =>
            {
                var penalty = urb.Penalty;
                if (urb.ReturnDate == null && !penalty.HasValue)
                    penalty = penaltyCalculator.CalculatePenalty(urb.Deadline);

                return new BorrowedBookDTO
                {
                    Id = urb.Id.Value,
                    BookId = urb.BookId.Value,
                    BookTitle = urb.BookTitle,
                    BookAuthor = urb.BookAuthor,
                    RoomName = urb.RoomName,
                    Borrow = urb.BorrowDate,
                    Deadline = urb.Deadline,
                    ReturnDate = urb.ReturnDate,
                    Penalty = penalty,
                    TotalExtendedDays = urb.TotalExtendedDays,
                    IsPenaltyPaid = urb.HasPenaltyPayment
                };
            })
            .OrderBy(b => b.Deadline)
            .ToArray();

        return ResponseFactory.List<UserRoomBook, BorrowedBookDTO, BorrowResponse>(bookDTOs);
    }
}
