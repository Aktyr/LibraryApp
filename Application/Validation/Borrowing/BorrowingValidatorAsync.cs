using LibApp.Core.Policies;

namespace LibApp.Application.Validation.Borrowing;

public class BorrowingValidatorAsync : IValidator
{
    private readonly BorrowingSettings _settings;
    public BorrowingValidatorAsync(IOptionsSnapshot<BorrowingSettings> settings) => _settings = settings.Value;

    /// <summary>
    /// Валидация выдачи книги
    /// </summary>
    public async Task<ValidationResponse> ValidateBorrowAsync(User user, RoomBook roomBook, int borrowDays, CancellationToken cancellationToken = default)
    {
        var policyErrors = new List<PolicyError>();

        if (user == null)
        {
            policyErrors.Add(new PolicyError(PolicyErrorCode.UserNotFound));
        }
        else
        {
            if (user.SubscriptionStatus != SubscriptionStatus.Active)
            {
                policyErrors.Add(new PolicyError(PolicyErrorCode.UserSubscriptionNotActive));
            }

            var activeBooksCount = user.RoomBooks?.Count(urb => !urb.IsReturned) ?? 0;
            if (activeBooksCount >= _settings.MaxBooksPerUser)
            {
                policyErrors.Add(new PolicyError(PolicyErrorCode.MaxBooksPerUserReached, _settings.MaxBooksPerUser));
            }

            var overdueBooks = user.RoomBooks?.Where(urb => !urb.IsReturned && urb.Deadline < DateTime.UtcNow) ?? Enumerable.Empty<UserRoomBook>();
            if (overdueBooks.Any())
            {
                policyErrors.Add(new PolicyError(PolicyErrorCode.UserHasOverdueBooks));
            }
        }

        if (roomBook == null)
        {
            policyErrors.Add(new PolicyError(PolicyErrorCode.RoomBookNotFound));
        }
        else if (roomBook.AvailableCount <= 0)
        {
            policyErrors.Add(new PolicyError(PolicyErrorCode.NoAvailableCopies));
        }

        policyErrors.AddRange(BorrowingPolicy.ValidateBorrow(borrowDays, _settings.MinBorrowDays, _settings.MaxBorrowDays));

        var errors = PolicyErrorFormatter.FormatAll(policyErrors);

        await Task.CompletedTask;
        return new ValidationResponse(!errors.Any(), errors) { PolicyErrors = policyErrors };
    }

    public async Task<ValidationResponse> ValidateExtendAsync(UserRoomBook userRoomBook, int extraDays, CancellationToken cancellationToken = default)
    {
        var policyErrors = new List<PolicyError>();

        if (userRoomBook == null)
        {
            policyErrors.Add(new PolicyError(PolicyErrorCode.UserRoomBookNotFound));
        }
        else if (userRoomBook.IsReturned)
        {
            policyErrors.Add(new PolicyError(PolicyErrorCode.UserRoomBookAlreadyReturned));
        }
        else
        {
            policyErrors.AddRange(BorrowingPolicy.ValidateExtend(
                userRoomBook.TotalExtendedDays, extraDays, _settings.MaxExtendDeadlineDays));
        }

        var errors = PolicyErrorFormatter.FormatAll(policyErrors);

        await Task.CompletedTask;
        return new ValidationResponse(!errors.Any(), errors) { PolicyErrors = policyErrors };
    }

    public async Task<ValidationResponse> ValidateReturnAsync(UserRoomBook userRoomBook, CancellationToken cancellationToken = default)
    {
        var policyErrors = new List<PolicyError>();

        if (userRoomBook == null)
        {
            policyErrors.Add(new PolicyError(PolicyErrorCode.UserRoomBookNotFound));
        }
        else if (userRoomBook.IsReturned)
        {
            policyErrors.Add(new PolicyError(PolicyErrorCode.UserRoomBookAlreadyReturned));
        }

        var errors = PolicyErrorFormatter.FormatAll(policyErrors);

        await Task.CompletedTask;
        return new ValidationResponse(!errors.Any(), errors) { PolicyErrors = policyErrors };
    }
}
