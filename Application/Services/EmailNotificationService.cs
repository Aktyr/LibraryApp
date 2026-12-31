using ISmtpClient = LibApp.Application.Interfaces.ISmtpClient;
using LibApp.Application.Resources;
using LibApp.Core.Resources;
using Microsoft.Extensions.Localization;

namespace LibApp.Application.Services;

public class EmailNotificationService(
    ILogger<EmailNotificationService> logger,
    EmailValidatorAsync validator,
    IOptions<NotificationSettings> settings,
    ISmtpClient smtpClient,
    IStringLocalizer<EmailMessages> localizer) : INotificationService, IService
{
    // settings.Value кешируем: IOptions.Value — стабильная ссылка на конфигурацию,
    // но чтение через свойство на каждом Log-вызове создаёт лишний шум.
    private readonly NotificationSettings _settings = settings.Value;
    private readonly IStringLocalizer<EmailMessages> _localizer = localizer;

    public async Task SendEmailAsync(string email, string subject, string body, CancellationToken cancellationToken = default)
    {
        // Валидация Email
        var validationResult = await validator.ValidateAsync(email, cancellationToken);
        if (!validationResult.IsValid)
            throw new LibValidationException { ExceptionDetails = validationResult.Errors };

        if (!_settings.Enabled)
        {
            logger.LogInformation("[EMAIL DISABLED] To: {Email}, Subject: {Subject}\n{Body}", email, subject, body);
            return;
        }

        // Обязательны только SmtpServer и FromEmail. SMTP-аутентификация — опциональна:
        // без username пароль не нужен, письма уйдут без AUTH (подходит для smtp4dev
        // и для провайдеров, принимающих почту без аутентификации).
        var missing = new List<string>();
        if (string.IsNullOrEmpty(_settings.SmtpServer))
            missing.Add("SmtpServer");
        if (string.IsNullOrEmpty(_settings.FromEmail))
            missing.Add("FromEmail");

        if (missing.Count > 0)
        {
            logger.LogWarning(
                "SMTP settings are incomplete. Missing keys: {MissingKeys}. Email not sent to {Email}. Password is not logged.",
                string.Join(", ", missing), email);
            return;
        }

        try
        {
            var mailMessage = new MailMessage
            {
                From = new MailAddress(_settings.FromEmail),
                Subject = subject,
                Body = body,
                IsBodyHtml = false
            };
            mailMessage.To.Add(email);

            await smtpClient.SendMailAsync(mailMessage, cancellationToken);
            logger.LogInformation("Email sent successfully to {Email}: {Subject}", email, subject);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to send email to {Email}", email);
            throw;
        }
    }

    /// <summary>
    /// Выводит в лог итоговую SMTP-конфигурацию при старте приложения:
    /// вкл/выкл, host:port, TLS-режим, auth да/нет. Вызывается один раз из Program.cs.
    /// </summary>
    public void LogSmtpConfiguration()
    {
        if (!_settings.Enabled)
        {
            logger.LogInformation("SMTP: выкл, почтовые уведомления отключены.");
            return;
        }

        var hasAuth = !string.IsNullOrWhiteSpace(_settings.SmtpUsername);
        var tlsMode = _settings.SmtpPort == 465
            ? "SslOnConnect (порт 465)"
            : _settings.RequireTls ? "STARTTLS" : "None";

        logger.LogInformation(
            "SMTP: вкл, host={Host}:{Port}, TLS={TlsMode}, auth={Auth}, from={FromEmail}",
            _settings.SmtpServer, _settings.SmtpPort, tlsMode, hasAuth ? "да" : "нет", _settings.FromEmail);
    }

    #region Рендеринг контента писем (для outbox — subject/body сохраняются в OutboxMessage)

    /// <summary>Формирует subject/body письма «Книга выдана» (HTML, локализовано).</summary>
    public (string Subject, string Body) RenderBorrowConfirmation(User user, UserRoomBook userRoomBook)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(userRoomBook);

        var subject = _localizer[nameof(EmailMessageKeys.BorrowConfirmation_Subject)];
        var body = string.Format(
            _localizer[nameof(EmailMessageKeys.BorrowConfirmation_Body)],
            user.FullName,
            userRoomBook.RoomBook.Book.Title,
            userRoomBook.RoomBook.Book.Author,
            userRoomBook.Deadline.Value.ToString("d"));

        return (subject, body);
    }

    /// <summary>Формирует subject/body письма «Напоминание о возврате» (HTML, локализовано).</summary>
    public (string Subject, string Body) RenderReturnReminder(User user, UserRoomBook userRoomBook)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(userRoomBook);

        var daysLeft = (userRoomBook.Deadline!.Value - DateTime.UtcNow).Days;
        var subject = string.Format(
            _localizer[nameof(EmailMessageKeys.ReturnReminder_Subject)],
            daysLeft);
        var body = string.Format(
            _localizer[nameof(EmailMessageKeys.ReturnReminder_Body)],
            user.FullName,
            userRoomBook.RoomBook.Book.Title,
            daysLeft,
            userRoomBook.Deadline.Value.ToString("d"));

        return (subject, body);
    }

    /// <summary>Формирует subject/body письма «Просрочка возврата» (HTML, локализовано).</summary>
    public (string Subject, string Body) RenderOverdueNotification(User user, UserRoomBook userRoomBook, decimal penalty)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(userRoomBook);

        var daysOverdue = (DateTime.UtcNow - userRoomBook.Deadline!.Value).Days;
        var subject = _localizer[nameof(EmailMessageKeys.OverdueNotification_Subject)];
        var body = string.Format(
            _localizer[nameof(EmailMessageKeys.OverdueNotification_Body)],
            user.FullName,
            userRoomBook.RoomBook.Book.Title,
            daysOverdue,
            penalty);

        return (subject, body);
    }

    /// <summary>Формирует subject/body письма «Заявка одобрена» (HTML, локализовано).</summary>
    public (string Subject, string Body) RenderBorrowRequestApproved(
        User user,
        BorrowRequest borrowRequest,
        IReadOnlyCollection<string> warnings)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(borrowRequest);
        ArgumentNullException.ThrowIfNull(warnings);

        var expiresAt = borrowRequest.ExpiresAt
            ?? throw new InvalidOperationException(
                $"Approved borrow request {borrowRequest.Id.Value} has no ExpiresAt");

        var bookTitle = borrowRequest.RoomBook.Book.Title;
        var subject = _localizer[nameof(EmailMessageKeys.BorrowRequestApproved_Subject)];

        string warningsHtml;
        if (warnings.Count > 0)
        {
            var items = string.Join("", warnings.Select(w => string.Format(
                _localizer[nameof(EmailMessageKeys.BorrowRequestApproved_WarningItem)], w)));
            warningsHtml = string.Format(
                _localizer[nameof(EmailMessageKeys.BorrowRequestApproved_WarningsHeader)], items);
        }
        else
        {
            warningsHtml = string.Empty;
        }

        var body = string.Format(
            _localizer[nameof(EmailMessageKeys.BorrowRequestApproved_Body)],
            user.FullName,
            bookTitle,
            expiresAt.ToString("dd.MM.yyyy HH:mm"),
            warningsHtml);

        return (subject, body);
    }

    /// <summary>Формирует subject/body письма «Заявка отклонена» (HTML, локализовано).</summary>
    public (string Subject, string Body) RenderBorrowRequestRejected(
        User user,
        BorrowRequest borrowRequest,
        string rejectReason)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(borrowRequest);

        var bookTitle = borrowRequest.RoomBook.Book.Title;
        var subject = _localizer[nameof(EmailMessageKeys.BorrowRequestRejected_Subject)];
        var body = string.Format(
            _localizer[nameof(EmailMessageKeys.BorrowRequestRejected_Body)],
            user.FullName,
            bookTitle,
            rejectReason);

        return (subject, body);
    }

    /// <summary>Формирует subject/body письма «Бронь истекла» (HTML, локализовано).</summary>
    public (string Subject, string Body) RenderBorrowRequestExpired(
        User user,
        BorrowRequest borrowRequest)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(borrowRequest);

        var bookTitle = borrowRequest.RoomBook.Book.Title;
        var subject = _localizer[nameof(EmailMessageKeys.BorrowRequestExpired_Subject)];
        var body = string.Format(
            _localizer[nameof(EmailMessageKeys.BorrowRequestExpired_Body)],
            user.FullName,
            bookTitle);

        return (subject, body);
    }

    #endregion

    public async Task SendBorrowConfirmationAsync(User user, UserRoomBook userRoomBook, CancellationToken cancellationToken)
    {
        var (subject, body) = RenderBorrowConfirmation(user, userRoomBook);
        await SendEmailAsync(user.Email, subject, body, cancellationToken);
    }

    public async Task SendReturnReminderAsync(User user, UserRoomBook userRoomBook, CancellationToken cancellationToken)
    {
        var (subject, body) = RenderReturnReminder(user, userRoomBook);
        await SendEmailAsync(user.Email, subject, body, cancellationToken);
    }

    public async Task SendOverdueNotificationAsync(User user, UserRoomBook userRoomBook, decimal penalty, CancellationToken cancellationToken)
    {
        var (subject, body) = RenderOverdueNotification(user, userRoomBook, penalty);
        await SendEmailAsync(user.Email, subject, body, cancellationToken);
    }

    public async Task SendBorrowRequestApprovedAsync(
        User user,
        BorrowRequest borrowRequest,
        IReadOnlyCollection<string> warnings,
        CancellationToken cancellationToken)
    {
        var (subject, body) = RenderBorrowRequestApproved(user, borrowRequest, warnings);
        await SendEmailAsync(user.Email, subject, body, cancellationToken);
    }
}
