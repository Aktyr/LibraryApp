namespace LibApp.ApplicationTests.Commands.Entities.BorrowRequests;

[TestFixture]
public class GetBorrowRequestsCommandTests
{
    private static User NewUser(string lastName, string firstName, string middleName = "") => new()
    {
        Id = new Id(Guid.NewGuid()),
        LastName = lastName,
        FirstName = firstName,
        MiddleName = middleName,
        Email = $"{lastName.ToLower()}@example.com",
        ContactInfo = $"{lastName.ToLower()}@example.com",
        SubscriptionStatus = SubscriptionStatus.Active,
        RoomBooks = []
    };

    private static RoomBook NewRoomBook(string title, string author = "Автор", string roomName = "Читальный зал")
    {
        var book = new Book
        {
            Id = new Id(Guid.NewGuid()),
            Title = title,
            Author = author
        };
        var room = new Room
        {
            Id = new Id(Guid.NewGuid()),
            Name = roomName,
            RoomBooks = []
        };

        return new RoomBook
        {
            Id = new Id(Guid.NewGuid()),
            BookCount = 1,
            BookId = book.Id,
            Book = book,
            RoomId = room.Id,
            Room = room
        };
    }

    private static BorrowRequest NewRequest(
        User user,
        RoomBook roomBook,
        BorrowRequestStatus status = BorrowRequestStatus.Pending,
        DateTime? createdAt = null,
        string? comment = null)
        => new()
        {
            Id = new Id(Guid.NewGuid()),
            UserId = user.Id,
            User = user,
            RoomBookId = roomBook.Id,
            RoomBook = roomBook,
            Status = status,
            CreatedAt = createdAt ?? DateTime.UtcNow,
            Comment = comment
        };

    [Test]
    public async Task Execute_NoRequests_ReturnsEmptyPage()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var command = new GetBorrowRequestsCommand(unitOfWork);

        // Act
        var result = await command.Execute(new GetBorrowRequestsRequest(), CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.Status, Is.EqualTo("Ok"));
            Assert.That(result.Message, Does.Contain("Found 0 borrow requests. Total: 0."));
            Assert.That(result.Data, Is.Empty);
            Assert.That(result.TotalCount, Is.Zero);
        });
    }

    [Test]
    public async Task Execute_FiltersByUserAndStatus()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var repo = (FakeRepository<BorrowRequest>)unitOfWork.GetRepository<BorrowRequest>();

        var reader = NewUser("Иванов", "Иван");
        var other = NewUser("Петров", "Пётр");
        var roomBook = NewRoomBook("Книга");

        var mine = NewRequest(reader, roomBook, BorrowRequestStatus.Approved);
        await repo.AddRangeAsync(
        [
            mine,
            NewRequest(reader, roomBook, BorrowRequestStatus.Pending),
            NewRequest(other, roomBook, BorrowRequestStatus.Approved)
        ], CancellationToken.None);

        var command = new GetBorrowRequestsCommand(unitOfWork);

        // Act
        var result = await command.Execute(new GetBorrowRequestsRequest
        {
            UserId = reader.Id.Value,
            Status = BorrowRequestStatus.Approved
        }, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.TotalCount, Is.EqualTo(1));
            Assert.That(result.Data, Has.Length.EqualTo(1));
            Assert.That(result.Data[0].Id, Is.EqualTo(mine.Id.Value));
        });
    }

    [Test]
    public async Task Execute_QueryMatchesUserOrBook()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var repo = (FakeRepository<BorrowRequest>)unitOfWork.GetRepository<BorrowRequest>();

        var ivanov = NewUser("Иванов", "Иван");
        var petrov = NewUser("Петров", "Пётр");

        await repo.AddRangeAsync(
        [
            NewRequest(ivanov, NewRoomBook("Чистый код")),
            NewRequest(petrov, NewRoomBook("Рефакторинг"))
        ], CancellationToken.None);

        var command = new GetBorrowRequestsCommand(unitOfWork);

        // Act
        var byUser = await command.Execute(
            new GetBorrowRequestsRequest { Query = "иванов" }, CancellationToken.None);
        var byBook = await command.Execute(
            new GetBorrowRequestsRequest { Query = "рефактор" }, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(byUser.Data, Has.Length.EqualTo(1));
            Assert.That(byUser.Data[0].BookTitle, Is.EqualTo("Чистый код"));
            Assert.That(byBook.Data, Has.Length.EqualTo(1));
            Assert.That(byBook.Data[0].UserFullName, Does.Contain("Петров"));
        });
    }

    [Test]
    public async Task Execute_PaginatesAndReturnsTotalCount()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var repo = (FakeRepository<BorrowRequest>)unitOfWork.GetRepository<BorrowRequest>();

        var reader = NewUser("Иванов", "Иван");
        var roomBook = NewRoomBook("Книга");
        var start = new DateTime(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc);

        await repo.AddRangeAsync(
            Enumerable.Range(1, 5)
                .Select(i => NewRequest(reader, roomBook, createdAt: start.AddHours(i)))
                .ToList(),
            CancellationToken.None);

        var command = new GetBorrowRequestsCommand(unitOfWork);

        // Act
        var firstPage = await command.Execute(
            new GetBorrowRequestsRequest { PageNumber = 1, PageSize = 2 }, CancellationToken.None);
        var lastPage = await command.Execute(
            new GetBorrowRequestsRequest { PageNumber = 3, PageSize = 2 }, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(firstPage.TotalCount, Is.EqualTo(5));
            Assert.That(firstPage.Data, Has.Length.EqualTo(2));
            Assert.That(lastPage.TotalCount, Is.EqualTo(5));
            Assert.That(lastPage.Data, Has.Length.EqualTo(1));
        });
    }

    [Test]
    public async Task Execute_DefaultSortIsNewestFirst()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var repo = (FakeRepository<BorrowRequest>)unitOfWork.GetRepository<BorrowRequest>();

        var reader = NewUser("Иванов", "Иван");
        var roomBook = NewRoomBook("Книга");
        var start = new DateTime(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc);

        await repo.AddRangeAsync(
        [
            NewRequest(reader, roomBook, createdAt: start),
            NewRequest(reader, roomBook, createdAt: start.AddHours(2)),
            NewRequest(reader, roomBook, createdAt: start.AddHours(1))
        ], CancellationToken.None);

        var command = new GetBorrowRequestsCommand(unitOfWork);

        // Act
        var result = await command.Execute(new GetBorrowRequestsRequest(), CancellationToken.None);

        // Assert
        Assert.That(
            result.Data.Select(r => r.CreatedAt),
            Is.EqualTo(new[] { start.AddHours(2), start.AddHours(1), start }));
    }

    [Test]
    public async Task Execute_SortsByBookTitle()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var repo = (FakeRepository<BorrowRequest>)unitOfWork.GetRepository<BorrowRequest>();

        var reader = NewUser("Иванов", "Иван");

        await repo.AddRangeAsync(
        [
            NewRequest(reader, NewRoomBook("Вторая")),
            NewRequest(reader, NewRoomBook("Третья")),
            NewRequest(reader, NewRoomBook("Первая"))
        ], CancellationToken.None);

        var command = new GetBorrowRequestsCommand(unitOfWork);

        // Act
        var result = await command.Execute(new GetBorrowRequestsRequest
        {
            SortBy = "book",
            SortDescending = true
        }, CancellationToken.None);

        // Assert
        Assert.That(
            result.Data.Select(r => r.BookTitle),
            Is.EqualTo(new[] { "Третья", "Первая", "Вторая" }));
    }
}
