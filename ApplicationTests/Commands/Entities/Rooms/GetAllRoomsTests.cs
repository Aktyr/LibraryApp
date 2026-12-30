namespace LibApp.ApplicationTests.Commands.Entities.Rooms;

[TestFixture]
public class GetAllRoomsTests
{
    [Test]
    public async Task Execute_GetAllRoomsFromRepositoryWithRooms_ReturnsAllRooms()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var roomRepo = (FakeRepository<Room>)unitOfWork.GetRepository<Room>();
        var rooms = new Bogus.Faker<Room>()
            .RuleFor(x => x.Id, f => new Id(Guid.NewGuid()))
            .RuleFor(x => x.Name, f => f.Name.FirstName())
            .RuleFor(x => x.RoomBooks, f => [])
            .Generate(7)
            .ToList();
        await roomRepo.AddRangeAsync(rooms.AsEnumerable(), CancellationToken.None);

        var getAllRooms = new GetAllRoomsCommand(unitOfWork);
        var request = new GetAllRoomsRequest { PageNumber = 1, PageSize = 20 };

        // Act
        var result = await getAllRooms.Execute(request, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result, Is.Not.Null);
            Assert.That(result.Rooms, Has.Length.EqualTo(7));
            Assert.That(result.TotalCount, Is.EqualTo(7));
            Assert.That(result.Status, Is.EqualTo("Ok"));

            // Без RoomBook в списке — счётчики нулевые
            foreach (var dto in result.Rooms)
            {
                Assert.That(dto.TotalBooks, Is.EqualTo(0));
                Assert.That(dto.BorrowedCount, Is.EqualTo(0));
            }
        });
    }

    [Test]
    public async Task Execute_GetAllRoomsFromEmptyRepository_ReturnsEmptyArray()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var getAllRooms = new GetAllRoomsCommand(unitOfWork);
        var request = new GetAllRoomsRequest { PageNumber = 1, PageSize = 20 };

        // Act
        var result = await getAllRooms.Execute(request, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result, Is.Not.Null);
            Assert.That(result.Rooms, Is.Not.Null);
            Assert.That(result.Rooms, Has.Length.EqualTo(0));
            Assert.That(result.TotalCount, Is.EqualTo(0));
        });
    }

    [Test]
    public async Task Execute_GetAllRoomsWithRoomBooks_ReturnsAggregatedCounts()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var roomRepo = (FakeRepository<Room>)unitOfWork.GetRepository<Room>();
        var roomBookRepo = (FakeRepository<RoomBook>)unitOfWork.GetRepository<RoomBook>();
        var roomId = new Id(Guid.NewGuid());
        var bookId1 = new Id(Guid.NewGuid());
        var bookId2 = new Id(Guid.NewGuid());

        var room = new Room
        {
            Id = roomId,
            Name = "Test Room",
            RoomBooks =
            [
                new()
                {
                    Id = new Id(Guid.NewGuid()),
                    BookCount = 5,
                    RoomId = roomId,
                    BookId = bookId1,
                    Book = new Book { Id = bookId1, Title = "Book 1" },
                    Room = new Room { Id = roomId, Name = "Test Room" }
                },
                new()
                {
                    Id = new Id(Guid.NewGuid()),
                    BookCount = 3,
                    RoomId = roomId,
                    BookId = bookId2,
                    Book = new Book { Id = bookId2, Title = "Book 2" },
                    Room = new Room { Id = roomId, Name = "Test Room" }
                }
            ]
        };
        await roomRepo.AddRangeAsync([room], CancellationToken.None);
        await roomBookRepo.AddRangeAsync(room.RoomBooks.ToList(), CancellationToken.None);

        var getAllRooms = new GetAllRoomsCommand(unitOfWork);
        var request = new GetAllRoomsRequest { PageNumber = 1, PageSize = 20 };

        // Act
        var result = await getAllRooms.Execute(request, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.Rooms, Has.Length.EqualTo(1));
            var roomDto = result.Rooms[0];
            Assert.That(roomDto.Id, Is.EqualTo(roomId.Value));
            Assert.That(roomDto.Name, Is.EqualTo("Test Room"));
            // TotalBooks = 5 + 3 = 8
            Assert.That(roomDto.TotalBooks, Is.EqualTo(8));
            // BorrowedCount = 0 (оба новых)
            Assert.That(roomDto.BorrowedCount, Is.EqualTo(0));
            Assert.That(result.Status, Is.EqualTo("Ok"));
        });
    }

    [Test]
    public async Task Execute_GetAllRoomsWithPagination_ReturnsPage()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var roomRepo = (FakeRepository<Room>)unitOfWork.GetRepository<Room>();
        var rooms = new Bogus.Faker<Room>()
            .RuleFor(x => x.Id, f => new Id(Guid.NewGuid()))
            .RuleFor(x => x.Name, f => f.Name.FirstName())
            .RuleFor(x => x.RoomBooks, f => [])
            .Generate(25)
            .ToList();
        await roomRepo.AddRangeAsync(rooms.AsEnumerable(), CancellationToken.None);

        var getAllRooms = new GetAllRoomsCommand(unitOfWork);

        // Страница 2, размер 10
        var request = new GetAllRoomsRequest { PageNumber = 2, PageSize = 10 };

        // Act
        var result = await getAllRooms.Execute(request, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.TotalCount, Is.EqualTo(25));
            Assert.That(result.Rooms, Has.Length.EqualTo(10)); // стр. 2: строки 11-20
        });
    }

    [Test]
    public async Task Execute_GetAllRoomsWithSearch_FiltersByName()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var roomRepo = (FakeRepository<Room>)unitOfWork.GetRepository<Room>();
        var rooms = new List<Room>
        {
            new() { Id = new Id(Guid.NewGuid()), Name = "Читальный зал", RoomBooks = [] },
            new() { Id = new Id(Guid.NewGuid()), Name = "Холл", RoomBooks = [] },
            new() { Id = new Id(Guid.NewGuid()), Name = "Архив", RoomBooks = [] }
        };
        await roomRepo.AddRangeAsync(rooms.AsEnumerable(), CancellationToken.None);

        var getAllRooms = new GetAllRoomsCommand(unitOfWork);
        var request = new GetAllRoomsRequest { Query = "зал", PageNumber = 1, PageSize = 20 };

        // Act
        var result = await getAllRooms.Execute(request, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.TotalCount, Is.EqualTo(1));
            Assert.That(result.Rooms, Has.Length.EqualTo(1));
            Assert.That(result.Rooms[0].Name, Is.EqualTo("Читальный зал"));
        });
    }

    [Test]
    public async Task Execute_GetAllRoomsUsesGetWithoutTracking_ReturnsDataWithoutTracking()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var roomRepo = (FakeRepository<Room>)unitOfWork.GetRepository<Room>();
        var rooms = new Bogus.Faker<Room>()
            .RuleFor(x => x.Id, f => new Id(Guid.NewGuid()))
            .RuleFor(x => x.Name, f => f.Name.FirstName())
            .RuleFor(x => x.RoomBooks, f => [])
            .Generate(3)
            .ToList();
        await roomRepo.AddRangeAsync(rooms.AsEnumerable(), CancellationToken.None);

        var getAllRooms = new GetAllRoomsCommand(unitOfWork);
        var request = new GetAllRoomsRequest { PageNumber = 1, PageSize = 20 };

        // Act
        var result = await getAllRooms.Execute(request, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.Rooms, Has.Length.EqualTo(3));
            Assert.That(result.TotalCount, Is.EqualTo(3));
        });
    }
}
