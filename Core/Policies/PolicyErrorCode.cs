namespace LibApp.Core.Policies;

/// <summary>
/// Коды ошибок политик валидации. Единственный источник текста — ресурсы
/// <c>Resources/PolicyMessages.resx</c>, ключ ресурса совпадает с именем кода.
/// </summary>
public enum PolicyErrorCode
{
    UserLastNameRequired,
    UserLastNameTooLong,
    UserFirstNameRequired,
    UserFirstNameTooLong,
    UserMiddleNameTooLong,
    UserContactRequired,
    UserContactTooLong,

    BookTitleRequired,
    BookTitleTooLong,
    BookAuthorRequired,
    BookAuthorTooLong,
    BookYearOutOfRange,
    BookPublisherRequired,
    BookGenreTooLong,
    BookDescriptionTooLong,
    BookImageUrlTooLong,
    BookImageUrlInvalid,

    RoomNameRequired,
    RoomNameTooLong,

    EmailRequired,
    EmailTooLong,
    EmailInvalid,

    PasswordRequired,
    PasswordTooShort,
    PasswordTooLong,
    PasswordRequiresUpper,
    PasswordRequiresLower,
    PasswordRequiresDigit,
    PasswordRequiresNonAlphanumeric,

    DiscardAmountMustBePositive,
    DiscardAmountExceedsTotal,
    DiscardAmountExceedsAvailable,
    DiscardLossCompensationRequired,
    DiscardCompensationNegative,
    DiscardApprovedByTooLong,

    BorrowingDaysOutOfRange,
    BorrowingExtraDaysMustBePositive,
    BorrowingExtendLimitExceeded,

    PenaltyPaymentNoPenalty,
    PenaltyPaymentBookNotReturned,
    PenaltyPaymentAlreadyPaid,

    RoomBookCountLessThanBorrowedAndReserved,

    UserNotFound,
    UserSubscriptionNotActive,
    MaxBooksPerUserReached,
    UserHasOverdueBooks,
    RoomBookNotFound,
    NoAvailableCopies,
    UserRoomBookNotFound,
    UserRoomBookAlreadyReturned,
    RoomBookCountNegative,
    RoomRequired,
    BookRequired,
    EmailAlreadyRegistered
}
