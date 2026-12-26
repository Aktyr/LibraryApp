namespace LibApp.ApplicationTests.Commands.Entities.Users;

[TestFixture]
public class GetUserRoomBooksQueryTests
{
    private static PenaltyCalculatorService CreatePenaltyService()
    {
        var optionsMock = new Mock<IOptionsSnapshot<PenaltySettings>>();
        optionsMock.Setup(x => x.Value).Returns(new PenaltySettings());
        return new PenaltyCalculatorService(optionsMock.Object);
    }

    [Test]
    public async Task Execute_WhenUserHasNoBooks_ReturnsEmptyList()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var query = new GetUserRoomBooksCommand(unitOfWork, CreatePenaltyService());

        var request = new GetUserBooksRequest { UserId = Guid.NewGuid() };

        // Act
        var result = await query.Execute(request, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.Status, Is.EqualTo("Ok"));
            Assert.That(result.Books, Is.Empty);
        });
    }

    [Test]
    public async Task Execute_WhenUserHasBooks_ReturnsSortedDTOs()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var repo = (FakeRepository<UserRoomBook>)unitOfWork.GetRepository<UserRoomBook>();

        var userId = Guid.NewGuid();
        var user = new User { Id = new Id(userId) };
        var book1 = new Book { Id = new Id(Guid.NewGuid()), Title = "Book 1", Author = "Author 1" };
        var book2 = new Book { Id = new Id(Guid.NewGuid()), Title = "Book 2", Author = "Author 2" };
        var roomA = new Room { Id = new Id(Guid.NewGuid()), Name = "Room A" };
        var roomB = new Room { Id = new Id(Guid.NewGuid()), Name = "Room B" };
        var urb1 = new UserRoomBook
        {
            Id = new Id(Guid.NewGuid()),
            UserId = user.Id,
            User = user,
            Deadline = DateTime.Now.AddDays(10), // Сдавать позже
            BorrowDate = DateTime.Now.AddDays(-2),
            RoomBook = new RoomBook
            {
                BookId = book1.Id, Book = book1, RoomId = roomA.Id, Room = roomA
            }
        };

        var urb2 = new UserRoomBook
        {
            Id = new Id(Guid.NewGuid()),
            UserId = user.Id,
            User = user,
            Deadline = DateTime.Now.AddDays(2), // Сдавать раньше
            BorrowDate = DateTime.Now.AddDays(-5),
            RoomBook = new RoomBook
            {
                BookId = book2.Id, Book = book2, RoomId = roomB.Id, Room = roomB
            }
        };

        await repo.AddRangeAsync([urb1, urb2], CancellationToken.None);

        var query = new GetUserRoomBooksCommand(unitOfWork, CreatePenaltyService());
        var request = new GetUserBooksRequest { UserId = userId };

        // Act
        var result = await query.Execute(request, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.Status, Is.EqualTo("Ok"));
            Assert.That(result.Books, Has.Length.EqualTo(2));

            // Проверка сортировки: OrderBy(b => b.Deadline) означает, что urb2 должен идти первым
            Assert.That(result.Books[0].BookTitle, Is.EqualTo("Book 2"));
            Assert.That(result.Books[1].BookTitle, Is.EqualTo("Book 1"));

            // Проверка проекции
            Assert.That(result.Books[0].RoomName, Is.EqualTo("Room B"));
            Assert.That(result.Books[0].Borrow, Is.EqualTo(urb2.BorrowDate));
            Assert.That(result.Books[0].BookId, Is.EqualTo(book2.Id.Value));
        });
    }

    [Test]
    public async Task Execute_WhenActiveBorrowIsOverdue_CalculatesPenaltyOnTheFly()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var repo = (FakeRepository<UserRoomBook>)unitOfWork.GetRepository<UserRoomBook>();

        var userId = Guid.NewGuid();
        var book = new Book { Id = new Id(Guid.NewGuid()), Title = "Book", Author = "Author" };
        var room = new Room { Id = new Id(Guid.NewGuid()), Name = "Room" };
        var borrow = new UserRoomBook
        {
            Id = new Id(Guid.NewGuid()),
            UserId = new Id(userId),
            Deadline = DateTime.UtcNow.AddDays(-3),
            BorrowDate = DateTime.UtcNow.AddDays(-20),
            Penalty = null,
            RoomBook = new RoomBook { BookId = book.Id, Book = book, RoomId = room.Id, Room = room }
        };

        await repo.AddRangeAsync([borrow], CancellationToken.None);

        var query = new GetUserRoomBooksCommand(unitOfWork, CreatePenaltyService());

        // Act
        var result = await query.Execute(
            new GetUserBooksRequest { UserId = userId }, CancellationToken.None);

        // Assert: 3 дня просрочки × 10 = 30
        Assert.That(result.Books[0].Penalty, Is.GreaterThan(0));
    }

    [Test]
    public async Task Execute_WhenPenaltyPaymentExists_MarksPenaltyAsPaid()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var repo = (FakeRepository<UserRoomBook>)unitOfWork.GetRepository<UserRoomBook>();

        var userId = Guid.NewGuid();
        var book = new Book { Id = new Id(Guid.NewGuid()), Title = "Book", Author = "Author" };
        var room = new Room { Id = new Id(Guid.NewGuid()), Name = "Room" };
        var borrowId = new Id(Guid.NewGuid());
        var borrow = new UserRoomBook
        {
            Id = borrowId,
            UserId = new Id(userId),
            Deadline = DateTime.UtcNow.AddDays(-3),
            ReturnDate = DateTime.UtcNow,
            Penalty = 30,
            RoomBook = new RoomBook { BookId = book.Id, Book = book, RoomId = room.Id, Room = room },
            PenaltyPayments =
            [
                new PenaltyPayment
                {
                    Id = new Id(Guid.NewGuid()),
                    UserRoomBookId = borrowId,
                    Amount = 30,
                    PaidAt = DateTime.UtcNow
                }
            ]
        };

        await repo.AddRangeAsync([borrow], CancellationToken.None);

        var query = new GetUserRoomBooksCommand(unitOfWork, CreatePenaltyService());

        // Act
        var result = await query.Execute(
            new GetUserBooksRequest { UserId = userId }, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.Books[0].Penalty, Is.EqualTo(30));
            Assert.That(result.Books[0].IsPenaltyPaid, Is.True);
        });
    }
}
