namespace LibApp.Core.Resources;

/// <summary>
/// Ключи ресурсов email-уведомлений (<c>Resources/EmailMessages.resx</c>).
/// Использование <see cref="nameof"/> вместо строковых литералов защищает
/// от опечаток и позволяет компилятору отслеживать переименование ключей.
/// </summary>
public enum EmailMessageKeys
{
    BorrowConfirmation_Subject,
    BorrowConfirmation_Body,
    ReturnReminder_Subject,
    ReturnReminder_Body,
    OverdueNotification_Subject,
    OverdueNotification_Body,
    BorrowRequestApproved_Subject,
    BorrowRequestApproved_Body,
    BorrowRequestApproved_WarningItem,
    BorrowRequestApproved_WarningsHeader,
    BorrowRequestRejected_Subject,
    BorrowRequestRejected_Body,
    BorrowRequestExpired_Subject,
    BorrowRequestExpired_Body
}
