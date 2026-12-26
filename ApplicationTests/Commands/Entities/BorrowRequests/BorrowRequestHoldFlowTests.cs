using LibApp.Application.Interfaces;
using LibApp.Application.Resources;
using LibApp.Application.Services;
using LibApp.Application.Validation;
using LibApp.Core.Entities;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;

using LibApp.ApplicationTests.Helpers;

namespace LibApp.ApplicationTests.Commands.Entities.BorrowRequests;

/// <summary>
/// Сценарий «Approve → ожидание срока брони → Issue» с управляемыми часами:
/// проверяет точный ExpiresAt, поведение выдачи до и после истечения брони
/// и записи аудита обеих команд.
/// </summary>
[TestFixture]
public class BorrowRequestHoldFlowTests
{
    private const int ReserveHoldHours = 48;
    private static readonly DateTimeOffset Start = new(2026, 3, 10, 9, 0, 0, TimeSpan.Zero);

    private sealed class Fixture
    {
        public required ManualTimeProvider Clock { get; init; }
        public required BorrowRequest Request { get; init; }
        public required ApproveBorrowRequestCommand Approve { get; init; }
        public required IssueBorrowRequestCommand Issue { get; init; }
        public required Mock<IBorrowingService> Borrowing { get; init; }
        public required Mock<IRepository<OutboxMessage>> OutboxRepo { get; init; }
        public required INotificationService NotificationService { get; init; }
        public required Mock<IAuditService> Audit { get; init; }
        public required Mock<IUnitOfWork> UnitOfWork { get; init; }
        public UserRoomBook? IssuedBorrow { get; set; }
    }

    private static Fixture CreateFixture()
    {
        var clock = new ManualTimeProvider(Start);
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

        var user = new User
        {
            Id = new Id(Guid.NewGuid()),
            LastName = "Иванов",
            FirstName = "Иван",
            MiddleName = "Иванович",
            Email = "ivanov@example.com",
            SubscriptionStatus = SubscriptionStatus.Active,
            RoomBooks = []
        };
        var roomBook = new RoomBook
        {
            Id = new Id(Guid.NewGuid()),
            BookCount = 5,
            BorrowedCount = 1,
            ReservedCount = 0,
            Book = new Book { Id = new Id(Guid.NewGuid()), Title = "Test Book", Author = "Test Author" },
            Room = new Room { Id = new Id(Guid.NewGuid()), Name = "Test Room" }
        };
        var request = new BorrowRequest
        {
            Id = new Id(Guid.NewGuid()),
            UserId = user.Id,
            User = user,
            RoomBookId = roomBook.Id,
            RoomBook = roomBook,
            Status = BorrowRequestStatus.Pending,
            CreatedAt = Start.UtcDateTime.AddHours(-1)
        };

        requestRepo
            .Setup(r => r.FirstOrDefaultAsync(
                It.IsAny<Expression<Func<BorrowRequest, bool>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(request);
        requestRepo
            .Setup(r => r.UpdateAsync(It.IsAny<BorrowRequest>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var currentUser = new Mock<ICurrentUserService>();
        currentUser.SetupGet(c => c.LibraryUserId).Returns(new Id(Guid.NewGuid()));

        var settingsSnapshot = new Mock<IOptionsSnapshot<BorrowingSettings>>();
        settingsSnapshot.SetupGet(s => s.Value).Returns(new BorrowingSettings
        {
            MaxBooksPerUser = 5,
            ReserveHoldHours = ReserveHoldHours
        });

        Fixture fixture = null!;
        var borrowing = new Mock<IBorrowingService>();
        borrowing
            .Setup(b => b.BorrowAsync(
                request.UserId,
                request.RoomBookId,
                14,
                request.Id,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(() =>
            {
                var now = clock.GetUtcNow().UtcDateTime;
                fixture.IssuedBorrow = new UserRoomBook
                {
                    Id = new Id(Guid.NewGuid()),
                    BorrowRequestId = request.Id,
                    BorrowDate = now,
                    Deadline = now.AddDays(14),
                    User = user,
                    RoomBook = roomBook
                };
                return fixture.IssuedBorrow;
            });

        var notificationService = new Mock<INotificationService>();
        notificationService
            .Setup(n => n.RenderBorrowRequestApproved(
                It.IsAny<User>(), It.IsAny<BorrowRequest>(), It.IsAny<IReadOnlyCollection<string>>()))
            .Returns(("Subject", "Body"));
        notificationService
            .Setup(n => n.RenderBorrowConfirmation(It.IsAny<User>(), It.IsAny<UserRoomBook>()))
            .Returns(("Subject", "Body"));

        var audit = new Mock<IAuditService>();
        audit
            .Setup(a => a.LogAsync(
                It.IsAny<AuditActionType>(),
                It.IsAny<string>(),
                It.IsAny<Guid?>(),
                It.IsAny<string?>(),
                It.IsAny<Id?>(),
                It.IsAny<string?>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        fixture = new Fixture
        {
            Clock = clock,
            Request = request,
            Borrowing = borrowing,
            OutboxRepo = outboxRepo,
            NotificationService = notificationService.Object,
            Audit = audit,
            UnitOfWork = unitOfWork,
            Approve = new ApproveBorrowRequestCommand(
                unitOfWork.Object,
                currentUser.Object,
                clock,
                settingsSnapshot.Object,
                notificationService.Object,
                audit.Object),
            Issue = new IssueBorrowRequestCommand(
                unitOfWork.Object,
                borrowing.Object,
                currentUser.Object,
                clock,
                notificationService.Object,
                audit.Object)
        };

        return fixture;
    }

    [Test]
    public async Task Approve_WaitWithinHold_Issue_SucceedsAndWritesBothAudits()
    {
        // Arrange
        var f = CreateFixture();

        // Act: Approve в Start, ожидание 47 часов, Issue до истечения 48-часовой брони.
        await f.Approve.Execute(
            new ApproveBorrowRequest { BorrowRequestId = f.Request.Id.Value },
            CancellationToken.None);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(f.Request.Status, Is.EqualTo(BorrowRequestStatus.Approved));
            Assert.That(f.Request.ProcessedAt, Is.EqualTo(Start.UtcDateTime));
            Assert.That(f.Request.ExpiresAt, Is.EqualTo(Start.UtcDateTime.AddHours(ReserveHoldHours)));

            f.Audit.Verify(a => a.LogAsync(
                AuditActionType.ApproveBorrowRequest,
                nameof(BorrowRequest),
                f.Request.Id.Value,
                It.Is<string?>(d =>
                    d != null &&
                    d.Contains("Одобрена заявка читателя «Иванов Иван Иванович» на книгу «Test Book»") &&
                    d.Contains("до: 12.03.2026")),
                null,
                null,
                It.IsAny<CancellationToken>()),
                Times.Once);
        }

        f.Clock.Advance(TimeSpan.FromHours(47));

        await f.Issue.Execute(
            new IssueBorrowRequest { BorrowRequestId = f.Request.Id.Value, BorrowDays = 14 },
            CancellationToken.None);

        // Assert
        using (Assert.EnterMultipleScope())
        {
            Assert.That(f.Request.Status, Is.EqualTo(BorrowRequestStatus.Completed));
            Assert.That(f.Request.PickedUpAt, Is.EqualTo(Start.UtcDateTime.AddHours(47)));
            // Бронь превратилась в выдачу: ReservedCount 1 → 0, AvailableCount не изменился.
            Assert.That(f.Request.RoomBook.ReservedCount, Is.EqualTo(0));
            Assert.That(f.Request.RoomBook.AvailableCount, Is.EqualTo(5 - 1 - 0));

            Assert.That(f.IssuedBorrow, Is.Not.Null);
            Assert.That(f.IssuedBorrow!.BorrowDate, Is.EqualTo(Start.UtcDateTime.AddHours(47)));
            Assert.That(f.IssuedBorrow.Deadline, Is.EqualTo(Start.UtcDateTime.AddDays(14).AddHours(47)));

            f.Audit.Verify(a => a.LogAsync(
                AuditActionType.Borrow,
                nameof(UserRoomBook),
                f.IssuedBorrow.Id.Value,
                It.Is<string?>(d =>
                    d != null &&
                    d.Contains("Выдана книга «Test Book» пользователю «Иванов Иван Иванович» по брони")),
                null,
                null,
                It.IsAny<CancellationToken>()),
                Times.Once);

            f.Audit.Verify(a => a.LogAsync(
                It.IsAny<AuditActionType>(), It.IsAny<string>(), It.IsAny<Guid?>(),
                It.IsAny<string?>(), It.IsAny<Id?>(), It.IsAny<string?>(),
                It.IsAny<CancellationToken>()),
                Times.Exactly(2));

            f.UnitOfWork.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Exactly(2));
            f.UnitOfWork.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);

            f.OutboxRepo.Verify(r => r.AddAsync(
                It.IsAny<OutboxMessage>(),
                It.IsAny<CancellationToken>()), Times.Exactly(2));
        }
    }

    [Test]
    public async Task Approve_WaitPastHold_Issue_ThrowsAndWritesOnlyApproveAudit()
    {
        // Arrange
        var f = CreateFixture();

        await f.Approve.Execute(
            new ApproveBorrowRequest { BorrowRequestId = f.Request.Id.Value },
            CancellationToken.None);

        // Ожидание дольше срока брони: 48 часов + 1 минута.
        f.Clock.Advance(TimeSpan.FromHours(ReserveHoldHours) + TimeSpan.FromMinutes(1));

        // Act & Assert
        using (Assert.EnterMultipleScope())
        {
            var ex = await Assert.ThrowsAsync<LibValidationException>(() => f.Issue.Execute(
                new IssueBorrowRequest { BorrowRequestId = f.Request.Id.Value, BorrowDays = 14 },
                CancellationToken.None));

            Assert.That(ex.ExceptionDetails, Has.Some.Contains("Бронь истекла 12.03.2026"));

            Assert.That(f.Request.Status, Is.EqualTo(BorrowRequestStatus.Approved));
            Assert.That(f.Request.RoomBook.ReservedCount, Is.EqualTo(1));
            Assert.That(f.IssuedBorrow, Is.Null);

            f.Borrowing.Verify(b => b.BorrowAsync(
                It.IsAny<Id>(), It.IsAny<Id>(), It.IsAny<int>(),
                It.IsAny<Id?>(), It.IsAny<CancellationToken>()),
                Times.Never);

            f.Audit.Verify(a => a.LogAsync(
                AuditActionType.Borrow, It.IsAny<string>(), It.IsAny<Guid?>(),
                It.IsAny<string?>(), It.IsAny<Id?>(), It.IsAny<string?>(),
                It.IsAny<CancellationToken>()),
                Times.Never);
            f.Audit.Verify(a => a.LogAsync(
                It.IsAny<AuditActionType>(), It.IsAny<string>(), It.IsAny<Guid?>(),
                It.IsAny<string?>(), It.IsAny<Id?>(), It.IsAny<string?>(),
                It.IsAny<CancellationToken>()),
                Times.Once);

            f.UnitOfWork.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
            f.UnitOfWork.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
            f.OutboxRepo.Verify(r => r.AddAsync(
                It.IsAny<OutboxMessage>(),
                It.IsAny<CancellationToken>()), Times.Once);
        }
    }
}
