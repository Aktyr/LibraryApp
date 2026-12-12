namespace LibApp.ApplicationTests.Commands.Entities.Rooms;

[TestFixture]
public class GetAvailableRoomBooksCommandTests
{
    private static RoomBook NewRoomBook(
        string title,
        string author,
        string roomName,
        int bookCount,
        int borrowedCount = 0,
        int reservedCount = 0)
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
            BookCount = bookCount,
            BorrowedCount = borrowedCount,
            ReservedCount = reservedCount,
            BookId = book.Id,
            Book = book,
            RoomId = room.Id,
            Room = room
        };
    }

    private static UserRoomBook NewActiveBorrow(Guid userId, RoomBook roomBook) => new()
    {
        Id = new Id(Guid.NewGuid()),
        UserId = new Id(userId),
        RoomBookId = roomBook.Id,
        RoomBook = roomBook,
        BorrowDate = DateTime.UtcNow,
        ReturnDate = null
    };

    [Test]
    public async Task Execute_NoRoomBooks_ReturnsEmptyPage()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var command = new GetAvailableRoomBooksCommand(unitOfWork);

        // Act
        var result = await command.Execute(new GetAvailableRoomBooksRequest(), CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.Status, Is.EqualTo("Ok"));
            Assert.That(result.Message, Does.Contain("Found 0 available book copies. Total: 0."));
            Assert.That(result.Data, Is.Empty);
            Assert.That(result.TotalCount, Is.Zero);
        });
    }

    [Test]
    public async Task Execute_ReturnsOnlyCopiesAvailableForBorrowing()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var roomBookRepo = (FakeRepository<RoomBook>)unitOfWork.GetRepository<RoomBook>();

        var available = NewRoomBook("Available", "Author", "Hall", bookCount: 2);
        var fullyBorrowed = NewRoomBook("Borrowed", "Author", "Hall", bookCount: 1, borrowedCount: 1);
        var fullyReserved = NewRoomBook("Reserved", "Author", "Hall", bookCount: 1, reservedCount: 1);
        await roomBookRepo.AddRangeAsync([available, fullyBorrowed, fullyReserved], CancellationToken.None);

        var command = new GetAvailableRoomBooksCommand(unitOfWork);

        // Act
        var result = await command.Execute(new GetAvailableRoomBooksRequest(), CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.TotalCount, Is.EqualTo(1));
            Assert.That(result.Data, Has.Length.EqualTo(1));
            Assert.That(result.Data[0].RoomBookId, Is.EqualTo(available.Id.Value));
            Assert.That(result.Data[0].Available, Is.EqualTo(2));
            Assert.That(result.Data[0].Total, Is.EqualTo(2));
        });
    }

    [Test]
    public async Task Execute_WithQuery_FiltersByTitleOrAuthor()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var roomBookRepo = (FakeRepository<RoomBook>)unitOfWork.GetRepository<RoomBook>();

        await roomBookRepo.AddRangeAsync(
        [
            NewRoomBook("Matching Title", "Author A", "Hall", bookCount: 1),
            NewRoomBook("Another Book", "Matching Author", "Hall", bookCount: 1),
            NewRoomBook("No Match", "Nobody", "Hall", bookCount: 1)
        ], CancellationToken.None);

        var command = new GetAvailableRoomBooksCommand(unitOfWork);

        // Act
        var byTitle = await command.Execute(
            new GetAvailableRoomBooksRequest { Query = "matching title" }, CancellationToken.None);
        var byAuthor = await command.Execute(
            new GetAvailableRoomBooksRequest { Query = "matching author" }, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(byTitle.Data, Has.Length.EqualTo(1));
            Assert.That(byTitle.Data[0].BookTitle, Is.EqualTo("Matching Title"));
            Assert.That(byAuthor.Data, Has.Length.EqualTo(1));
            Assert.That(byAuthor.Data[0].BookTitle, Is.EqualTo("Another Book"));
        });
    }

    [Test]
    public async Task Execute_ExcludesBooksTheUserAlreadyHolds()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var roomBookRepo = (FakeRepository<RoomBook>)unitOfWork.GetRepository<RoomBook>();
        var userRoomBookRepo = (FakeRepository<UserRoomBook>)unitOfWork.GetRepository<UserRoomBook>();

        var userId = Guid.NewGuid();
        var held = NewRoomBook("Held", "Author", "Hall", bookCount: 1);
        var free = NewRoomBook("Free", "Author", "Hall", bookCount: 1);
        await roomBookRepo.AddRangeAsync([held, free], CancellationToken.None);
        await userRoomBookRepo.AddRangeAsync([NewActiveBorrow(userId, held)], CancellationToken.None);

        var command = new GetAvailableRoomBooksCommand(unitOfWork);

        // Act
        var result = await command.Execute(
            new GetAvailableRoomBooksRequest { UserId = userId }, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.TotalCount, Is.EqualTo(1));
            Assert.That(result.Data, Has.Length.EqualTo(1));
            Assert.That(result.Data[0].BookTitle, Is.EqualTo("Free"));
        });
    }

    [Test]
    public async Task Execute_PaginatesAndReturnsTotalCount()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var roomBookRepo = (FakeRepository<RoomBook>)unitOfWork.GetRepository<RoomBook>();

        await roomBookRepo.AddRangeAsync(
            Enumerable.Range(1, 5)
                .Select(i => NewRoomBook($"Book {i}", "Author", "Hall", bookCount: 1)),
            CancellationToken.None);

        var command = new GetAvailableRoomBooksCommand(unitOfWork);

        // Act
        var firstPage = await command.Execute(
            new GetAvailableRoomBooksRequest { PageNumber = 1, PageSize = 2 }, CancellationToken.None);
        var lastPage = await command.Execute(
            new GetAvailableRoomBooksRequest { PageNumber = 3, PageSize = 2 }, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(firstPage.TotalCount, Is.EqualTo(5));
            Assert.That(firstPage.Data, Has.Length.EqualTo(2));
            Assert.That(lastPage.TotalCount, Is.EqualTo(5));
            Assert.That(lastPage.Data, Has.Length.EqualTo(1));
            Assert.That(lastPage.Data[0].BookTitle, Is.EqualTo("Book 5"));
        });
    }

    [Test]
    public async Task Execute_SortsByAvailableDescending()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var roomBookRepo = (FakeRepository<RoomBook>)unitOfWork.GetRepository<RoomBook>();

        await roomBookRepo.AddRangeAsync(
        [
            NewRoomBook("Few", "Author", "Hall", bookCount: 1),
            NewRoomBook("Many", "Author", "Hall", bookCount: 5),
            NewRoomBook("Some", "Author", "Hall", bookCount: 3)
        ], CancellationToken.None);

        var command = new GetAvailableRoomBooksCommand(unitOfWork);

        // Act
        var result = await command.Execute(
            new GetAvailableRoomBooksRequest { SortBy = "available", SortDescending = true },
            CancellationToken.None);

        // Assert
        Assert.That(result.Data.Select(x => x.BookTitle), Is.EqualTo(new[] { "Many", "Some", "Few" }));
    }
}
