namespace LibApp.Application.Commands.Settings;

public class GetBorrowingSettingsCommand(IOptionsSnapshot<BorrowingSettings> settings)
    : IGetQuery<EmptyRequest, BorrowingSettingsResponse>, ICommand
{
    public Task<BorrowingSettingsResponse> Execute(EmptyRequest request, CancellationToken cancellationToken)
    {
        var s = settings.Value;
        var dto = new BorrowingSettingsDTO
        {
            MaxBooksPerUser = s.MaxBooksPerUser,
            MaxExtendDeadlineDays = s.MaxExtendDeadlineDays,
            MinBorrowDays = s.MinBorrowDays,
            MaxBorrowDays = s.MaxBorrowDays,
            ReserveHoldHours = s.ReserveHoldHours,
            MaxActiveRequestsPerUser = s.MaxActiveRequestsPerUser,
            PageSize = s.PageSize
        };

        return Task.FromResult(
            new BorrowingSettingsResponse("Ok", "Borrowing settings retrieved successfully.", dto));
    }
}