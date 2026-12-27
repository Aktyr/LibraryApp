using LibApp.Core.Enums;

namespace LibApp.Application.Commands.Reports;

/// <summary>
/// Отчёт «Штрафы»: все выдачи с начисленным штрафом, с признаком оплаты.
/// </summary>
public class GetPenaltiesReportCommand(IUnitOfWork unitOfWork)
    : IGetQuery<EmptyRequest, PenaltiesReportResponse>, ICommand
{
    public async Task<PenaltiesReportResponse> Execute(EmptyRequest request, CancellationToken ct)
    {
        var repo = unitOfWork.GetRepository<UserRoomBook>();
        var raw = await repo.ExecuteQueryIgnoringFiltersAsync(query => query
            .Where(urb => urb.Penalty.HasValue && urb.Penalty.Value > 0)
            .Select(urb => new
            {
                urb.Id,
                UserId = urb.User.Id,
                urb.User.LastName,
                urb.User.FirstName,
                urb.User.MiddleName,
                urb.User.IsDeleted,
                BookTitle = urb.RoomBook.Book.Title,
                BookAuthor = urb.RoomBook.Book.Author,
                RoomName = urb.RoomBook.Room.Name,
                urb.BorrowDate,
                urb.Deadline,
                urb.Penalty,
                urb.PenaltyPayments
            }), ct);

        var dtos = raw
            .OrderBy(x => x.PenaltyPayments.Count == 0)
            .ThenBy(x => x.BorrowDate)
            .Select(x => new PenaltyReportDTO(
                x.Id.Value,
                x.UserId.Value,
                $"{x.LastName} {x.FirstName} {x.MiddleName}".Trim(),
                x.IsDeleted,
                x.BookTitle,
                x.BookAuthor,
                x.RoomName,
                x.BorrowDate,
                x.Deadline,
                x.Penalty!.Value,
                x.PenaltyPayments.Count > 0 ? PenaltyPaymentStatus.Paid : PenaltyPaymentStatus.Unpaid,
                x.PenaltyPayments.FirstOrDefault()?.PaidAt,
                x.PenaltyPayments.FirstOrDefault()?.PaidByUser != null
                    ? $"{x.PenaltyPayments.FirstOrDefault()!.PaidByUser.LastName} {x.PenaltyPayments.FirstOrDefault()!.PaidByUser.FirstName}".Trim()
                    : null))
            .ToArray();

        return ResponseFactory.Found<UserRoomBook, PenaltyReportDTO, PenaltiesReportResponse>(dtos);
    }
}