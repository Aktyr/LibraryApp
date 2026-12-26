using LibApp.Application.Interfaces;
using LibApp.Application.Resources;
using LibApp.Application.Services;
using LibApp.Core.Entities;
using LibApp.Core.Enums;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Moq;
using ISmtpClient = LibApp.Application.Interfaces.ISmtpClient;

namespace LibApp.ApplicationTests.Services;

[TestFixture]
public class EmailOutboxWorkerTests
{
    private sealed class TestableWorker : EmailOutboxWorker
    {
        public TestableWorker(
            IServiceScopeFactory scopeFactory,
            ILogger<EmailOutboxWorker> logger,
            IOptions<NotificationSettings> settings)
            : base(scopeFactory, logger, settings) { }

        public Task ProcessPendingWithUoW(IUnitOfWork uow, ISmtpClient smtp, CancellationToken ct)
            => base.ProcessPendingAsync(uow, smtp, ct);

        public Task SendSingleWithUoW(IUnitOfWork uow, ISmtpClient smtp, OutboxMessage message, CancellationToken ct)
            => base.SendSingleAsync(uow, smtp, message, ct);
    }

    private static (TestableWorker Worker,
                    Mock<IUnitOfWork> UnitOfWork,
                    Mock<ISmtpClient> Smtp,
                    Mock<IRepository<OutboxMessage>> OutboxRepo,
                    NotificationSettings Settings,
                    Mock<IServiceScopeFactory> ScopeFactory)
        CreateWorker()
    {
        var unitOfWork = new Mock<IUnitOfWork>();
        var outboxRepo = new Mock<IRepository<OutboxMessage>>();
        var smtp = new Mock<ISmtpClient>();
        var scopeFactory = new Mock<IServiceScopeFactory>();

        var serviceProvider = new Mock<IServiceProvider>();
        serviceProvider.Setup(p => p.GetService(typeof(IUnitOfWork))).Returns(unitOfWork.Object);
        serviceProvider.Setup(p => p.GetService(typeof(IRepository<OutboxMessage>))).Returns(outboxRepo.Object);
        serviceProvider.Setup(p => p.GetService(typeof(ISmtpClient))).Returns(smtp.Object);

        var scope = new Mock<IServiceScope>();
        scope.SetupGet(s => s.ServiceProvider).Returns(serviceProvider.Object);
        scopeFactory.Setup(f => f.CreateScope()).Returns(scope.Object);

        unitOfWork.Setup(u => u.GetRepository<OutboxMessage>()).Returns(outboxRepo.Object);
        unitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        unitOfWork.Setup(u => u.ExecuteOutboxQueryAsync(
                It.IsAny<string>(), It.IsAny<CancellationToken>(), It.IsAny<object[]>()))
            .ReturnsAsync(new List<OutboxMessage>());

        var settings = new NotificationSettings
        {
            Enabled = true,
            SmtpServer = "smtp.test.com",
            SmtpPort = 587,
            FromEmail = "from@test.com"
        };

        var worker = new TestableWorker(
            scopeFactory.Object,
            new Mock<ILogger<EmailOutboxWorker>>().Object,
            Options.Create(settings));

        return (worker, unitOfWork, smtp, outboxRepo, settings, scopeFactory);
    }

    private static OutboxMessage NewPendingMessage(string email = "user@example.com",
        string messageType = "BorrowRequestApproved", int attempts = 0, int maxAttempts = 5)
    {
        return new OutboxMessage
        {
            Id = new Id(Guid.NewGuid()),
            CreatedAt = DateTime.UtcNow.AddMinutes(-10),
            EmailTo = email,
            Subject = "Test Subject",
            Body = "<p>Test Body</p>",
            IsHtml = true,
            Attempts = attempts,
            MaxAttempts = maxAttempts,
            MessageType = messageType
        };
    }

    [Test]
    public async Task ProcessPendingAsync_NoMessages_DoesNothing()
    {
        // Arrange
        var (worker, unitOfWork, smtp, _, _, _) = CreateWorker();
        unitOfWork.Setup(u => u.ExecuteOutboxQueryAsync(
                It.IsAny<string>(), It.IsAny<CancellationToken>(), It.IsAny<object[]>()))
            .ReturnsAsync(new List<OutboxMessage>());

        // Act
        await worker.ProcessPendingWithUoW(unitOfWork.Object, smtp.Object, CancellationToken.None);

        // Assert
        smtp.Verify(s => s.SendMailAsync(It.IsAny<MailMessage>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task SendSingleAsync_Success_MarksSent()
    {
        // Arrange
        var (worker, unitOfWork, smtp, _, _, _) = CreateWorker();
        var message = NewPendingMessage();
        smtp.Setup(s => s.SendMailAsync(It.IsAny<MailMessage>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        // Act
        await worker.SendSingleWithUoW(unitOfWork.Object, smtp.Object, message, CancellationToken.None);

        // Assert
        using (Assert.EnterMultipleScope())
        {
            Assert.That(message.Status, Is.EqualTo(OutboxStatus.Sent));
            Assert.That(message.ProcessedAt, Is.Not.Null);
            Assert.That(message.LastError, Is.Null);
        }
    }

    [Test]
    public async Task SendSingleAsync_Failure_IncrementsAttemptsAndSchedulesRetry()
    {
        // Arrange
        var (worker, unitOfWork, smtp, _, _, _) = CreateWorker();
        var message = NewPendingMessage(attempts: 0, maxAttempts: 5);
        smtp.Setup(s => s.SendMailAsync(It.IsAny<MailMessage>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new SmtpException("SMTP error"));

        // Act
        await worker.SendSingleWithUoW(unitOfWork.Object, smtp.Object, message, CancellationToken.None);

        // Assert
        using (Assert.EnterMultipleScope())
        {
            Assert.That(message.Attempts, Is.EqualTo(1));
            Assert.That(message.Status, Is.EqualTo(OutboxStatus.Pending));
            Assert.That(message.NextAttemptAt, Is.Not.Null);
            Assert.That(message.NextAttemptAt!.Value, Is.GreaterThan(DateTime.UtcNow));
            Assert.That(message.LastError, Is.EqualTo("SMTP error"));
        }
    }

    [Test]
    public async Task SendSingleAsync_MaxAttemptsExceeded_MarksFailed()
    {
        // Arrange
        var (worker, unitOfWork, smtp, _, _, _) = CreateWorker();
        var message = NewPendingMessage(attempts: 4, maxAttempts: 5);
        smtp.Setup(s => s.SendMailAsync(It.IsAny<MailMessage>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new SmtpException("SMTP error"));

        // Act
        await worker.SendSingleWithUoW(unitOfWork.Object, smtp.Object, message, CancellationToken.None);

        // Assert
        using (Assert.EnterMultipleScope())
        {
            Assert.That(message.Attempts, Is.EqualTo(5));
            Assert.That(message.Status, Is.EqualTo(OutboxStatus.Failed));
            Assert.That(message.ProcessedAt, Is.Not.Null);
        }
    }

    [Test]
    public async Task ProcessPendingAsync_SendsMessageAndUpdatesStatus()
    {
        // Arrange
        var (worker, unitOfWork, smtp, _, _, _) = CreateWorker();
        var message = NewPendingMessage();
        var messages = new List<OutboxMessage> { message };

        unitOfWork.Setup(u => u.ExecuteOutboxQueryAsync(
                It.IsAny<string>(), It.IsAny<CancellationToken>(), It.IsAny<object[]>()))
            .ReturnsAsync(messages);
        smtp.Setup(s => s.SendMailAsync(It.IsAny<MailMessage>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        // Act
        await worker.ProcessPendingWithUoW(unitOfWork.Object, smtp.Object, CancellationToken.None);

        // Assert
        smtp.Verify(s => s.SendMailAsync(It.IsAny<MailMessage>(), It.IsAny<CancellationToken>()), Times.Once);
        Assert.That(message.Status, Is.EqualTo(OutboxStatus.Sent));
    }

    [Test]
    public async Task ProcessPendingAsync_SmtpFailure_RetriesWithBackoff()
    {
        // Arrange
        var (worker, unitOfWork, smtp, _, _, _) = CreateWorker();
        var message = NewPendingMessage(attempts: 0, maxAttempts: 3);
        var messages = new List<OutboxMessage> { message };

        unitOfWork.Setup(u => u.ExecuteOutboxQueryAsync(
                It.IsAny<string>(), It.IsAny<CancellationToken>(), It.IsAny<object[]>()))
            .ReturnsAsync(messages);
        smtp.Setup(s => s.SendMailAsync(It.IsAny<MailMessage>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new SmtpException("SMTP error"));

        // Act
        await worker.ProcessPendingWithUoW(unitOfWork.Object, smtp.Object, CancellationToken.None);

        // Assert
        using (Assert.EnterMultipleScope())
        {
            Assert.That(message.Attempts, Is.EqualTo(1));
            Assert.That(message.Status, Is.EqualTo(OutboxStatus.Pending));
            Assert.That(message.NextAttemptAt, Is.Not.Null);
            Assert.That(message.NextAttemptAt!.Value - DateTime.UtcNow, Is.GreaterThan(TimeSpan.FromSeconds(1)));
        }
    }
}
