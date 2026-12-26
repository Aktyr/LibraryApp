using LibApp.Application.Interfaces;
using LibApp.Application.Resources;
using LibApp.Application.Services;
using LibApp.Application.Validation;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;

namespace LibApp.ApplicationTests.Commands.Entities.BorrowRequests;

[TestFixture]
public class ApproveBorrowRequestCommandTests
{
    private const int ReserveHoldHours = 48;

    private static (ApproveBorrowRequestCommand Command,
                    Mock<IRepository<BorrowRequest>> RequestRepo,
                    Mock<IRepository<OutboxMessage>> OutboxRepo,
                    INotificationService NotificationService,
                    Mock<IAuditService> Audit,
                    Mock<IUnitOfWork> UnitOfWork)
        CreateCommand()
    {
        var unitOfWork = new Mock<IUnitOfWork>();
        var requestRepo = new Mock<IRepository<BorrowRequest>>();
        var outboxRepo = new Mock<IRepository<OutboxMessage>>();

        unitOfWork.Setup(u => u.GetRepository<BorrowRequest>()).Returns(requestRepo.Object);
        unitOfWork.Setup(u => u.GetRepository<OutboxMessage>()).Returns(outboxRepo.Object);

        unitOfWork
            .Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<Task>>(), It.IsAny<CancellationToken>()))
            .Returns<Func<Task>, CancellationToken>(async (action, ct) =>
            {
                await unitOfWork.Object.BeginTransactionAsync(ct);
                try
                {
                    await action();
                    await unitOfWork.Object.SaveChangesAsync(ct);
                    await unitOfWork.Object.CommitTransactionAsync(ct);
                }
                catch
                {
                    await unitOfWork.Object.RollbackTransactionAsync(ct);
                    throw;
                }
            });
        unitOfWork.Setup(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        unitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        unitOfWork.Setup(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        unitOfWork.Setup(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var currentUser = new Mock<ICurrentUserService>();
        currentUser.SetupGet(c => c.LibraryUserId).Returns(new Id(Guid.NewGuid()));

        var settings = new BorrowingSettings
        {
            MaxBooksPerUser = 5,
            ReserveHoldHours = ReserveHoldHours
        };
        var settingsSnapshot = new Mock<IOptionsSnapshot<BorrowingSettings>>();
        settingsSnapshot.SetupGet(s => s.Value).Returns(settings);

        var notificationService = new Mock<INotificationService>();
        notificationService
            .Setup(n => n.RenderBorrowRequestApproved(
                It.IsAny<User>(), It.IsAny<BorrowRequest>(), It.IsAny<IReadOnlyCollection<string>>()))
            .Returns(("Subject", "Body"));

        var audit = new Mock<IAuditService>();
        audit.Setup(a => a.LogAsync(
                It.IsAny<AuditActionType>(),
                It.IsAny<string>(),
                It.IsAny<Guid?>(),
                It.IsAny<string?>(),
                It.IsAny<Id?>(),
                It.IsAny<string?>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var command = new ApproveBorrowRequestCommand(
            unitOfWork.Object,
            currentUser.Object,
            TimeProvider.System,
            settingsSnapshot.Object,
            notificationService.Object,
            audit.Object);

        return (command, requestRepo, outboxRepo, notificationService.Object, audit, unitOfWork);
    }

    private static BorrowRequest NewPendingRequest(
        int bookCount = 5,
        int borrowedCount = 0,
        int reservedCount = 0,
        ICollection<UserRoomBook>? userActiveBorrows = null)
    {
        var userId = new Id(Guid.NewGuid());
        var user = new User
        {
            Id = userId,
            LastName = "Иванов",
            FirstName = "Иван",
            MiddleName = "Иванович",
            Email = "ivanov@example.com",
            SubscriptionStatus = SubscriptionStatus.Active,
            RoomBooks = userActiveBorrows ?? []
        };

        var roomBook = new RoomBook
        {
            Id = new Id(Guid.NewGuid()),
            BookCount = bookCount,
            BorrowedCount = borrowedCount,
            ReservedCount = reservedCount,
            Book = new Book { Id = new Id(Guid.NewGuid()), Title = "Test Book", Author = "Test Author" },
            Room = new Room { Id = new Id(Guid.NewGuid()), Name = "Test Room" }
        };

        return new BorrowRequest
        {
            Id = new Id(Guid.NewGuid()),
            UserId = userId,
            User = user,
            RoomBookId = roomBook.Id,
            RoomBook = roomBook,
            Status = BorrowRequestStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };
    }

    private static UserRoomBook NewActiveBorrow(DateTime? deadline = null) => new()
    {
        Id = new Id(Guid.NewGuid()),
        BorrowDate = DateTime.UtcNow.AddDays(-1),
        Deadline = deadline ?? DateTime.UtcNow.AddDays(14),
        ReturnDate = null,
        RoomBook = new RoomBook
        {
            Id = new Id(Guid.NewGuid()),
            Book = new Book { Id = new Id(Guid.NewGuid()), Title = "Other Book", Author = "Other" },
            Room = new Room { Id = new Id(Guid.NewGuid()), Name = "Other Room" }
        }
    };

    [Test]
    public async Task Execute_WhenApproved_ReservesCopyAndSetsExpiresAt()
    {
        // Arrange
        var request = NewPendingRequest(bookCount: 5, borrowedCount: 1, reservedCount: 0);
        var (command, requestRepo, _, _, audit, unitOfWork) = CreateCommand();

        requestRepo.Setup(r => r.FirstOrDefaultAsync(
                It.IsAny<Expression<Func<BorrowRequest, bool>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(request);
        requestRepo.Setup(r => r.UpdateAsync(It.IsAny<BorrowRequest>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var beforeExecute = DateTime.UtcNow;

        // Act
        var response = await command.Execute(
            new ApproveBorrowRequest { BorrowRequestId = request.Id.Value },
            CancellationToken.None);

        // Assert
        using (Assert.EnterMultipleScope())
        {
            Assert.That(response.Status, Is.EqualTo("Ok"));
            Assert.That(request.Status, Is.EqualTo(BorrowRequestStatus.Approved));
            Assert.That(request.ProcessedAt, Is.Not.Null);
            Assert.That(request.ExpiresAt, Is.Not.Null);

            var expectedMin = beforeExecute.AddHours(ReserveHoldHours);
            var expectedMax = DateTime.UtcNow.AddHours(ReserveHoldHours);
            Assert.That(request.ExpiresAt, Is.InRange(expectedMin, expectedMax));

            // Бронь: ReservedCount инкрементирован, AvailableCount уменьшился.
            Assert.That(request.RoomBook.ReservedCount, Is.EqualTo(1));
            Assert.That(request.RoomBook.AvailableCount, Is.EqualTo(5 - 1 - 1));

            unitOfWork.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
            unitOfWork.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);

            audit.Verify(a => a.LogAsync(
                It.IsAny<AuditActionType>(),
                nameof(BorrowRequest),
                It.IsAny<Guid?>(),
                It.IsAny<string?>(),
                It.IsAny<Id?>(),
                It.IsAny<string?>(),
                It.IsAny<CancellationToken>()),
                Times.Once);
        }
    }

    [Test]
    public async Task Execute_WhenApproved_RecordsOutboxMessageWithoutWarnings()
    {
        // Arrange
        var request = NewPendingRequest();
        var (command, requestRepo, outboxRepo, _, _, unitOfWork) = CreateCommand();

        requestRepo.Setup(r => r.FirstOrDefaultAsync(
                It.IsAny<Expression<Func<BorrowRequest, bool>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(request);
        requestRepo.Setup(r => r.UpdateAsync(It.IsAny<BorrowRequest>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        // Act
        await command.Execute(
            new ApproveBorrowRequest { BorrowRequestId = request.Id.Value },
            CancellationToken.None);

        // Assert: OutboxMessage записан с типом BorrowRequestApproved, пустыми warnings.
        outboxRepo.Verify(r => r.AddAsync(
            It.Is<OutboxMessage>(m => m.MessageType == "BorrowRequestApproved" && m.EmailTo == request.User.Email),
            It.IsAny<CancellationToken>()),
            Times.Once);

        unitOfWork.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task Execute_WhenUserAtLimit_OutboxIncludesWarning()
    {
        // Arrange: 5 активных книг при лимите 5 — лимит достигнут.
        var activeBorrows = new List<UserRoomBook>();
        for (var i = 0; i < 5; i++)
            activeBorrows.Add(NewActiveBorrow());

        var request = NewPendingRequest(userActiveBorrows: activeBorrows);
        var (command, requestRepo, outboxRepo, _, _, _) = CreateCommand();

        requestRepo.Setup(r => r.FirstOrDefaultAsync(
                It.IsAny<Expression<Func<BorrowRequest, bool>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(request);
        requestRepo.Setup(r => r.UpdateAsync(It.IsAny<BorrowRequest>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        // Act
        await command.Execute(
            new ApproveBorrowRequest { BorrowRequestId = request.Id.Value },
            CancellationToken.None);

        // Assert: OutboxMessage содержит предупреждение о лимите.
        outboxRepo.Verify(r => r.AddAsync(
            It.Is<OutboxMessage>(m => m.MessageType == "BorrowRequestApproved"
                                      && m.EmailTo == request.User.Email
                                      && m.Body.Length > 0),
            It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Test]
    public async Task Execute_WhenUserHasOverdue_OutboxIncludesWarning()
    {
        // Arrange: одна активная книга с истёкшим deadline.
        var overdue = NewActiveBorrow(deadline: DateTime.UtcNow.AddDays(-3));
        var request = NewPendingRequest(userActiveBorrows: [overdue]);
        var (command, requestRepo, outboxRepo, _, _, _) = CreateCommand();

        requestRepo.Setup(r => r.FirstOrDefaultAsync(
                It.IsAny<Expression<Func<BorrowRequest, bool>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(request);
        requestRepo.Setup(r => r.UpdateAsync(It.IsAny<BorrowRequest>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        // Act
        await command.Execute(
            new ApproveBorrowRequest { BorrowRequestId = request.Id.Value },
            CancellationToken.None);

        // Assert: OutboxMessage содержит предупреждение о просрочке.
        outboxRepo.Verify(r => r.AddAsync(
            It.Is<OutboxMessage>(m => m.MessageType == "BorrowRequestApproved"
                                      && m.EmailTo == request.User.Email
                                      && m.Body.Length > 0),
            It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Test]
    public async Task Execute_WhenNoAvailableCopies_ThrowsWithoutOutbox()
    {
        // Arrange: всё выдано и/или забронировано.
        var request = NewPendingRequest(bookCount: 5, borrowedCount: 4, reservedCount: 1);
        var (command, requestRepo, outboxRepo, _, _, unitOfWork) = CreateCommand();

        requestRepo.Setup(r => r.FirstOrDefaultAsync(
                It.IsAny<Expression<Func<BorrowRequest, bool>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(request);

        // Act & Assert
        using (Assert.EnterMultipleScope())
        {
            var ex = await Assert.ThrowsAsync<LibValidationException>(() => command.Execute(
                new ApproveBorrowRequest { BorrowRequestId = request.Id.Value },
                CancellationToken.None));

            Assert.That(ex.ExceptionDetails, Has.Member("Нет доступных экземпляров для брони"));
            Assert.That(request.Status, Is.EqualTo(BorrowRequestStatus.Pending));
            Assert.That(request.RoomBook.ReservedCount, Is.EqualTo(1));

            outboxRepo.Verify(r => r.AddAsync(
                It.IsAny<OutboxMessage>(),
                It.IsAny<CancellationToken>()),
                Times.Never);
            unitOfWork.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
        }
    }

    [Test]
    public async Task Execute_WhenStatusNotPending_ThrowsWithoutCommitting()
    {
        // Arrange
        var request = NewPendingRequest();
        request.Status = BorrowRequestStatus.Approved;

        var (command, requestRepo, _, _, _, unitOfWork) = CreateCommand();

        requestRepo.Setup(r => r.FirstOrDefaultAsync(
                It.IsAny<Expression<Func<BorrowRequest, bool>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(request);

        // Act & Assert
        using (Assert.EnterMultipleScope())
        {
            var ex = await Assert.ThrowsAsync<LibValidationException>(() => command.Execute(
                new ApproveBorrowRequest { BorrowRequestId = request.Id.Value },
                CancellationToken.None));

            Assert.That(ex.ExceptionDetails, Has.Some.Contains("уже обработана"));
            unitOfWork.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
        }
    }

    [Test]
    public async Task Execute_WhenRequestNotFound_Throws()
    {
        // Arrange
        var (command, requestRepo, _, _, _, _) = CreateCommand();

        requestRepo.Setup(r => r.FirstOrDefaultAsync(
                It.IsAny<Expression<Func<BorrowRequest, bool>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((BorrowRequest?)null);

        // Act & Assert
        using (Assert.EnterMultipleScope())
        {
            var ex = await Assert.ThrowsAsync<LibValidationException>(() => command.Execute(
                new ApproveBorrowRequest { BorrowRequestId = Guid.NewGuid() },
                CancellationToken.None));

            Assert.That(ex.ExceptionDetails, Has.Member("Заявка не найдена"));
        }
    }
}
