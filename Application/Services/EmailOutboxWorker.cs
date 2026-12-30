using ISmtpClient = LibApp.Application.Interfaces.ISmtpClient;
using LibApp.Application.Interfaces;
using LibApp.Core.Entities;
using LibApp.Core.Enums;
using Microsoft.Extensions.DependencyInjection;

namespace LibApp.Application.Services;

/// <summary>
/// Фоновый сервис извлечения сообщений из outbox и отправки через SMTP.
/// Использует <c>FOR UPDATE SKIP LOCKED</c>, чтобы несколько экземпляров воркера
/// не обрабатывали одни и те же сообщения одновременно. Повтор при сбое SMTP —
/// с экспоненциальным бэкоффом, лимит попыток задаётся в каждом сообщении
/// (<see cref="OutboxMessage.MaxAttempts"/>), по истечении — статус <c>Failed</c>.
/// </summary>
public class EmailOutboxWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<EmailOutboxWorker> logger,
    IOptions<NotificationSettings> settings) : BackgroundService
{
    private const int BatchSize = 50;
    private const int PollIntervalMs = 30_000;

    private NotificationSettings Settings => settings.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("EmailOutboxWorker запущен.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                var smtpClient = scope.ServiceProvider.GetRequiredService<ISmtpClient>();
                await ProcessPendingAsync(unitOfWork, smtpClient, stoppingToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "EmailOutboxWorker: необработанная ошибка при обработке outbox");
            }

            await Task.Delay(PollIntervalMs, stoppingToken);
        }

        logger.LogInformation("EmailOutboxWorker остановлен.");
    }

    protected async Task ProcessPendingAsync(IUnitOfWork unitOfWork, ISmtpClient smtpClient, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;

        // FOR UPDATE SKIP LOCKED: строки, уже захваченные другим воркерем,
        // пропускаются — каждый экземпляр обрабатывает только свои сообщения.
        var sql = $$"""
            SELECT id, "CreatedAt", "ProcessedAt", "Status", "EmailTo", "Subject", "Body",
                   "IsHtml", "Attempts", "MaxAttempts", "LastError", "NextAttemptAt", "MessageType"
            FROM library."OutboxMessages"
            WHERE "Status" = 'Pending'
              AND ("NextAttemptAt" IS NULL OR "NextAttemptAt" <= @p0)
            ORDER BY "CreatedAt"
            LIMIT @p1
            FOR UPDATE SKIP LOCKED
            """;

        var messages = await unitOfWork.ExecuteOutboxQueryAsync(sql, cancellationToken, now, BatchSize);

        if (messages.Count == 0)
            return;

        foreach (var message in messages)
        {
            await SendSingleAsync(unitOfWork, smtpClient, message, cancellationToken);
        }
    }

    protected async Task SendSingleAsync(IUnitOfWork unitOfWork, ISmtpClient smtpClient, OutboxMessage message, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        message.Attempts++;

        try
        {
            var mailMessage = new System.Net.Mail.MailMessage
            {
                From = new System.Net.Mail.MailAddress(Settings.FromEmail),
                Subject = message.Subject,
                Body = message.Body,
                IsBodyHtml = message.IsHtml
            };
            mailMessage.To.Add(message.EmailTo);

            await smtpClient.SendMailAsync(mailMessage, cancellationToken);

            message.Status = OutboxStatus.Sent;
            message.ProcessedAt = now;
            message.LastError = null;

            await unitOfWork.SaveChangesAsync(cancellationToken);

            logger.LogInformation(
                "Outbox {MessageType} отправлено на {EmailTo} (попытка {Attempts})",
                message.MessageType, message.EmailTo, message.Attempts);
        }
        catch (Exception ex)
        {
            message.LastError = ex.Message;
            message.NextAttemptAt = now.AddSeconds(Math.Pow(2, Math.Min(message.Attempts, 10)));

            if (message.Attempts >= message.MaxAttempts)
            {
                message.Status = OutboxStatus.Failed;
                message.ProcessedAt = now;
                logger.LogError(ex,
                    "Outbox {MessageType} на {EmailTo} превысил лимит попыток ({Attempts}), статус Failed",
                    message.MessageType, message.EmailTo, message.Attempts);
            }
            else
            {
                message.Status = OutboxStatus.Pending;
                logger.LogWarning(ex,
                    "Outbox {MessageType} на {EmailTo} не отправлен, попытка {Attempts}/{MaxAttempts}, повтор через {NextAttemptAt}",
                    message.MessageType, message.EmailTo, message.Attempts, message.MaxAttempts, message.NextAttemptAt);
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
    }
}
