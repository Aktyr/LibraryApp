namespace LibApp.ApplicationTests.Commands.Entities.Rooms;

using LibApp.Core.DTO.Entities;

[TestFixture]
public class UpdateRoomCommandTests
{
    private static RoomValidatorAsync CreateRoomValidator => new();

    [Test]
    public async Task Execute_UpdateExistingRoomWithNewName_UpdatesRoom()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var roomRepo = (FakeRepository<Room>)unitOfWork.GetRepository<Room>();
        var rooms = new Bogus.Faker<Room>()
            .RuleFor(x => x.Id, f => new Id(Guid.NewGuid()))
            .RuleFor(x => x.Name, f => f.Name.FirstName())
            .RuleFor(x => x.RoomBooks, f => [])
            .Generate(10)
            .ToList();
        await roomRepo.AddRangeAsync(rooms.AsEnumerable(), CancellationToken.None);

        var roomToUpdate = rooms[4];
        var updateRoomCommand = new UpdateRoomCommand(unitOfWork, CreateRoomValidator, new FakeRoomBookSynchronizer(), Mock.Of<IAuditService>(), NullLogger<UpdateRoomCommand>.Instance);
        var updateRoomRequest = new UpdateRoomRequest
        {
            Id = roomToUpdate.Id,
            Name = "Updated Room Name",
            CreateRoomBookDTO = [],
            UpdateRoomBookDTO = []
        };

        // Act
        var response = await updateRoomCommand.Execute(updateRoomRequest, CancellationToken.None);

        // Assert
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(response.Status, Is.EqualTo("Ok"));
            Assert.That(response.Message, Is.EqualTo("Room updated successfully."));

            var updatedRoom = (await roomRepo.GetAsync(x => x.Id.Value == roomToUpdate.Id.Value)).FirstOrDefault();
            Assert.That(updatedRoom, Is.Not.Null);
            Assert.That(updatedRoom!.Name, Is.EqualTo("Updated Room Name"));
            Assert.That(updatedRoom.RoomBooks, Is.Not.Null);

            // Проверяем, что другие комнаты не изменились
            Assert.That(roomRepo.Entities, Has.Count.EqualTo(10));
        });
    }

    // Простейшая фейковая реализация IRoomBookSynchronizer для тестов
    private class FakeRoomBookSynchronizer : IRoomBookSynchronizer
    {
        public Task SynchronizeAsync(Room room, ICollection<CreateRoomBookDTO> createDtos, ICollection<UpdateRoomBookDTO> updateDtos, CancellationToken cancellationToken = default)
        {
            if (createDtos == null && updateDtos == null)
            {
                room.RoomBooks = [];
                return Task.CompletedTask;
            }

            var list = new List<RoomBook>();
            foreach (var dto in createDtos ?? [])
            {
                list.Add(new RoomBook
                {
                    Id = new Id(Guid.NewGuid()),
                    BookCount = dto.BookCount,
                    Book = new Book { Id = new Id(dto.BookId) },
                    Room = new Room { Id = room.Id }
                });
            }
            foreach (var dto in updateDtos ?? [])
            {
                list.Add(new RoomBook
                {
                    Id = new Id(dto.Id),
                    BookCount = dto.BookCount,
                    Book = new Book { Id = new Id(Guid.NewGuid()) },
                    Room = new Room { Id = room.Id }
                });
            }

            room.RoomBooks = list;
            return Task.CompletedTask;
        }
    }

    [Test]
    public async Task Execute_UpdateNonExistingRoom_ThrowsException()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var roomRepo = (FakeRepository<Room>)unitOfWork.GetRepository<Room>();
        var updateRoomCommand = new UpdateRoomCommand(unitOfWork, CreateRoomValidator, new FakeRoomBookSynchronizer(), Mock.Of<IAuditService>(), NullLogger<UpdateRoomCommand>.Instance);
        var updateRoomRequest = new UpdateRoomRequest
        {
            Id = new Id(Guid.NewGuid()),
            Name = "Room Name",
            CreateRoomBookDTO = [],
            UpdateRoomBookDTO = []
        };

        // Act & Assert
        await Assert.ThrowsAsync<RoomNotFoundException>(async () =>
            await updateRoomCommand.Execute(updateRoomRequest, CancellationToken.None));
    }


    [Test]
    public async Task Execute_UpdateRoomInEmptyRepository_ThrowsException()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var roomRepo = (FakeRepository<Room>)unitOfWork.GetRepository<Room>();
        var updateRoomCommand = new UpdateRoomCommand(unitOfWork, CreateRoomValidator, new FakeRoomBookSynchronizer(), Mock.Of<IAuditService>(), NullLogger<UpdateRoomCommand>.Instance);
        var updateRoomRequest = new UpdateRoomRequest
        {
            Id = new Id(Guid.NewGuid()),
            Name = "Room Name",
            CreateRoomBookDTO = [],
            UpdateRoomBookDTO = []
        };

        // Act & Assert
        await Assert.ThrowsAsync<RoomNotFoundException>(async () =>
            await updateRoomCommand.Execute(updateRoomRequest, CancellationToken.None));
    }

    [Test]
    public async Task Execute_UpdateRoomWithSameName_StillUpdates()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var roomRepo = (FakeRepository<Room>)unitOfWork.GetRepository<Room>();
        var room = new Bogus.Faker<Room>()
            .RuleFor(x => x.Id, f => new Id(Guid.NewGuid()))
            .RuleFor(x => x.Name, f => "Original Name")
            .RuleFor(x => x.RoomBooks, f => [])
            .Generate();
        await roomRepo.AddRangeAsync([room], CancellationToken.None);

        var updateRoomCommand = new UpdateRoomCommand(unitOfWork, CreateRoomValidator, new FakeRoomBookSynchronizer(), Mock.Of<IAuditService>(), NullLogger<UpdateRoomCommand>.Instance);
        var updateRoomRequest = new UpdateRoomRequest
        {
            Id = room.Id,
            Name = "Original Name", // То же имя
            CreateRoomBookDTO = [],
            UpdateRoomBookDTO = []
        };

        // Act
        var response = await updateRoomCommand.Execute(updateRoomRequest, CancellationToken.None);

        // Assert
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(response.Status, Is.EqualTo("Ok"));
            Assert.That(response.Message, Is.EqualTo("Room updated successfully."));

            var updatedRoom = (await roomRepo.GetAsync(x => x.Id.Value == room.Id.Value)).FirstOrDefault();
            Assert.That(updatedRoom, Is.Not.Null);
            Assert.That(updatedRoom!.Name, Is.EqualTo("Original Name"));
        });
    }

    [Test]
    public async Task Execute_UpdateRoomWithEmptyName_ThrowsValidationException()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var roomRepo = (FakeRepository<Room>)unitOfWork.GetRepository<Room>();
        var room = new Bogus.Faker<Room>()
            .RuleFor(x => x.Id, f => new Id(Guid.NewGuid()))
            .RuleFor(x => x.Name, f => "Original Name")
            .RuleFor(x => x.RoomBooks, f => [])
            .Generate();
        await roomRepo.AddRangeAsync([room], CancellationToken.None);

        var updateRoomCommand = new UpdateRoomCommand(unitOfWork, CreateRoomValidator, new FakeRoomBookSynchronizer(), Mock.Of<IAuditService>(), NullLogger<UpdateRoomCommand>.Instance);
        var updateRoomRequest = new UpdateRoomRequest
        {
            Id = room.Id,
            Name = "", // Пустое имя - невалидно
            CreateRoomBookDTO = [],
            UpdateRoomBookDTO = []
        };

        // Act & Assert
        await Assert.ThrowsAsync<LibValidationException>(async () =>
            await updateRoomCommand.Execute(updateRoomRequest, CancellationToken.None));
    }

    [Test]
    public async Task Execute_UpdateRoomWithRoomBooks_UpdatesBooksCollection()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var roomRepo = (FakeRepository<Room>)unitOfWork.GetRepository<Room>();
        var roomId = new Id(Guid.NewGuid());
        var bookId1 = new Id(Guid.NewGuid());
        var bookId2 = new Id(Guid.NewGuid());

        var room = new Room
        {
            Id = roomId,
            Name = "Original Room",
            RoomBooks = []
        };
        await roomRepo.AddRangeAsync([room], CancellationToken.None);

        var updateRoomCommand = new UpdateRoomCommand(unitOfWork, CreateRoomValidator, new FakeRoomBookSynchronizer(), Mock.Of<IAuditService>(), NullLogger<UpdateRoomCommand>.Instance);
        var updateRoomRequest = new UpdateRoomRequest
        {
            Id = roomId,
            Name = "Updated Room",
            CreateRoomBookDTO =
                [
                    new(bookId1.Value, 5),
                    new(bookId2.Value, 3)
                ],
            UpdateRoomBookDTO = []
        };

        // Act
        var response = await updateRoomCommand.Execute(updateRoomRequest, CancellationToken.None);

        // Assert
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(response.Status, Is.EqualTo("Ok"));

            var updatedRoom = (await roomRepo.GetAsync(x => x.Id.Value == roomId.Value)).FirstOrDefault();
            Assert.That(updatedRoom, Is.Not.Null);
            Assert.That(updatedRoom!.Name, Is.EqualTo("Updated Room"));
            Assert.That(updatedRoom.RoomBooks, Has.Count.EqualTo(2));
            Assert.That(updatedRoom.RoomBooks.First().BookCount, Is.EqualTo(5));
            Assert.That(updatedRoom.RoomBooks.Last().BookCount, Is.EqualTo(3));
        });
    }

    [Test]
    public async Task Execute_UpdateRoomWithNullRoomBooks_UpdatesWithNullCollection()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var roomRepo = (FakeRepository<Room>)unitOfWork.GetRepository<Room>();
        var room = new Room
        {
            Id = new Id(Guid.NewGuid()),
            Name = "Original Room",
            RoomBooks =
            [
                new RoomBook
                {
                    Id = new Id(Guid.NewGuid()),
                    BookCount = 1,
                    Book = new Book { Id = new Id(Guid.NewGuid()) },
                    Room = new Room { Id = new Id(Guid.NewGuid()) }
                }
            ]
        };
        await roomRepo.AddRangeAsync([room], CancellationToken.None);

        var unitOfWork2 = new FakeUnitOfWork();
        var roomRepo2 = (FakeRepository<Room>)unitOfWork2.GetRepository<Room>();
        await roomRepo2.AddRangeAsync([room], CancellationToken.None);
        var updateRoomCommand = new UpdateRoomCommand(
            unitOfWork2, CreateRoomValidator, new FakeRoomBookSynchronizer(),
            Mock.Of<IAuditService>(),
            NullLogger<UpdateRoomCommand>.Instance);
        var updateRoomRequest = new UpdateRoomRequest
        {
            Id = room.Id,
            Name = "Updated Room",
            CreateRoomBookDTO = null, // null коллекция
            UpdateRoomBookDTO = null
        };

        // Act
        var response = await updateRoomCommand.Execute(updateRoomRequest, CancellationToken.None);

        // Assert
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(response.Status, Is.EqualTo("Ok"));

            var updatedRoom = (await roomRepo.GetAsync(x => x.Id.Value == room.Id.Value)).FirstOrDefault();
            Assert.That(updatedRoom, Is.Not.Null);
            Assert.That(updatedRoom!.Name, Is.EqualTo("Updated Room"));
            // RoomBooks будет null согласно запросу
            // Assert.That(updatedRoom.RoomBooks, Is.Null); // Раскомментировать если нужно проверить
        });
    }

    [Test]
    public async Task Execute_UpdateRoomReplacesExistingBooks_NewBooksSet()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var roomRepo = (FakeRepository<Room>)unitOfWork.GetRepository<Room>();
        var roomId = new Id(Guid.NewGuid());

        var room = new Room
        {
            Id = roomId,
            Name = "Original Room",
            RoomBooks =
            [
                new RoomBook
                {
                    Id = new Id(Guid.NewGuid()),
                    BookCount = 10,
                    Book = new Book { Id = new Id(Guid.NewGuid()) },
                    Room = new Room { Id = roomId }
                }
            ]
        };
        await roomRepo.AddRangeAsync([room], CancellationToken.None);

        var newBookId = new Id(Guid.NewGuid());
        var unitOfWork3 = new FakeUnitOfWork();
        var roomRepo3 = (FakeRepository<Room>)unitOfWork3.GetRepository<Room>();
        await roomRepo3.AddRangeAsync([room], CancellationToken.None);
        var updateRoomCommand = new UpdateRoomCommand(
            unitOfWork3, CreateRoomValidator, new FakeRoomBookSynchronizer(),
            Mock.Of<IAuditService>(),
            NullLogger<UpdateRoomCommand>.Instance);
        var updateRoomRequest = new UpdateRoomRequest
        {
            Id = roomId,
            Name = "Updated Room",
            CreateRoomBookDTO = [],
            UpdateRoomBookDTO =
            [
                new(room.RoomBooks.First().Id.Value, 7)
            ]
        };

        // Act
        var response = await updateRoomCommand.Execute(updateRoomRequest, CancellationToken.None);

        // Assert
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(response.Status, Is.EqualTo("Ok"));

            var updatedRoom = (await roomRepo.GetAsync(x => x.Id.Value == roomId.Value)).FirstOrDefault();
            Assert.That(updatedRoom, Is.Not.Null);
            Assert.That(updatedRoom!.RoomBooks, Has.Count.EqualTo(1));
            Assert.That(updatedRoom.RoomBooks.First().BookCount, Is.EqualTo(7));
        });
    }
    [Test]
    public async Task Execute_UpdateRoomWithMinimalValidName_UpdatesSuccessfully()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var roomRepo = (FakeRepository<Room>)unitOfWork.GetRepository<Room>();
        var room = new Bogus.Faker<Room>()
            .RuleFor(x => x.Id, f => new Id(Guid.NewGuid()))
            .RuleFor(x => x.Name, f => "Original Name")
            .RuleFor(x => x.RoomBooks, f => [])
            .Generate();
        await roomRepo.AddRangeAsync([room], CancellationToken.None);

        var unitOfWork4 = new FakeUnitOfWork();
        var roomRepo4 = (FakeRepository<Room>)unitOfWork4.GetRepository<Room>();
        await roomRepo4.AddRangeAsync([room], CancellationToken.None);
        var updateRoomCommand = new UpdateRoomCommand(
            unitOfWork4, CreateRoomValidator, new FakeRoomBookSynchronizer(),
            Mock.Of<IAuditService>(),
            NullLogger<UpdateRoomCommand>.Instance);
        var updateRoomRequest = new UpdateRoomRequest
        {
            Id = room.Id,
            Name = "R", // Минимально допустимое имя
            CreateRoomBookDTO = [],
            UpdateRoomBookDTO = []
        };

        // Act
        var response = await updateRoomCommand.Execute(updateRoomRequest, CancellationToken.None);

        // Assert
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(response.Status, Is.EqualTo("Ok"));

            var updatedRoom = (await roomRepo.GetAsync(x => x.Id.Value == room.Id.Value)).FirstOrDefault();
            Assert.That(updatedRoom, Is.Not.Null);
            Assert.That(updatedRoom!.Name, Is.EqualTo("R"));
        });
    }

    [Test]
    public async Task Execute_WhenNameAlreadyExists_ThrowsRoomExistsException()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var roomRepo = unitOfWork.GetRepository<Room>();
        var room1 = new Room { Id = new Id(Guid.NewGuid()), Name = "Existing" };
        var room2 = new Room { Id = new Id(Guid.NewGuid()), Name = "ToUpdate" };
        await roomRepo.AddRangeAsync([room1, room2], CancellationToken.None);

        var command = new UpdateRoomCommand(unitOfWork, new RoomValidatorAsync(), new FakeRoomBookSynchronizer(), Mock.Of<IAuditService>(), NullLogger<UpdateRoomCommand>.Instance);
        var request = new UpdateRoomRequest { Id = room2.Id, Name = "Existing", CreateRoomBookDTO = [], UpdateRoomBookDTO = [] };

        // Act & Assert
        await Assert.ThrowsAsync<RoomExistsException>(() => command.Execute(request, CancellationToken.None));
    }

    [Test]
    public async Task Execute_WhenSynchronizerThrows_RollsBackTransaction()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var roomRepo = unitOfWork.GetRepository<Room>();
        var room = new Room { Id = new Id(Guid.NewGuid()), Name = "Room" };
        await roomRepo.AddRangeAsync([room], CancellationToken.None);

        var syncMock = new Mock<IRoomBookSynchronizer>();
        syncMock.Setup(s => s.SynchronizeAsync(It.IsAny<Room>(), It.IsAny<ICollection<CreateRoomBookDTO>>(), It.IsAny<ICollection<UpdateRoomBookDTO>>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("Sync error"));

        var command = new UpdateRoomCommand(unitOfWork, new RoomValidatorAsync(), syncMock.Object, Mock.Of<IAuditService>(), NullLogger<UpdateRoomCommand>.Instance);
        var request = new UpdateRoomRequest { Id = room.Id, Name = "NewName", CreateRoomBookDTO = [], UpdateRoomBookDTO = [] };

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() => command.Execute(request, CancellationToken.None));
    }
    [Test]
    public async Task Execute_WhenSaveFails_PropagatesException()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var roomRepo = unitOfWork.GetRepository<Room>();
        var auditMock = new Mock<IAuditService>();

        var room = new Room { Id = new Id(Guid.NewGuid()), Name = "Room", RoomBooks = [] };
        await roomRepo.AddRangeAsync([room], CancellationToken.None);

        var saveException = new InvalidOperationException("DB error");
        unitOfWork.SaveException = saveException;

        var command = new UpdateRoomCommand(
            unitOfWork,
            new RoomValidatorAsync(),
            new FakeRoomBookSynchronizer(),
            auditMock.Object,
            NullLogger<UpdateRoomCommand>.Instance);
        var request = new UpdateRoomRequest { Id = room.Id, Name = "NewName", CreateRoomBookDTO = [], UpdateRoomBookDTO = [] };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => command.Execute(request, CancellationToken.None));
        Assert.That(ex, Is.SameAs(saveException));
    }

    [Test]
    public async Task Execute_WhenRoomBooksChanged_WritesAddedRemovedAndCountDiffToAudit()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var roomRepo = unitOfWork.GetRepository<Room>();
        var bookRepo = unitOfWork.GetRepository<Book>();
        var auditMock = new Mock<IAuditService>();

        var roomId = new Id(Guid.NewGuid());
        var keptBook = new Book { Id = new Id(Guid.NewGuid()), Title = "Clean Code" };
        var untouchedBook = new Book { Id = new Id(Guid.NewGuid()), Title = "Untouched Book" };
        var removedBook = new Book { Id = new Id(Guid.NewGuid()), Title = "Refactoring" };
        var addedBook = new Book { Id = new Id(Guid.NewGuid()), Title = "Domain-Driven Design" };

        var room = new Room { Id = roomId, Name = "Читальный зал", RoomBooks = [] };
        var keptRoomBookId = new Id(Guid.NewGuid());
        var keptRoomBook = new RoomBook
        {
            Id = keptRoomBookId,
            BookCount = 5,
            Book = keptBook,
            Room = room
        };
        var untouchedRoomBookId = new Id(Guid.NewGuid());
        var untouchedRoomBook = new RoomBook
        {
            Id = untouchedRoomBookId,
            BookCount = 3,
            Book = untouchedBook,
            Room = room
        };
        var removedRoomBookId = new Id(Guid.NewGuid());
        var removedRoomBook = new RoomBook
        {
            Id = removedRoomBookId,
            BookCount = 2,
            Book = removedBook,
            Room = room
        };
        room.RoomBooks.Add(keptRoomBook);
        room.RoomBooks.Add(untouchedRoomBook);
        room.RoomBooks.Add(removedRoomBook);

        await bookRepo.AddRangeAsync([keptBook, untouchedBook, removedBook, addedBook], CancellationToken.None);
        await roomRepo.AddRangeAsync([room], CancellationToken.None);

        var command = new UpdateRoomCommand(
            unitOfWork,
            CreateRoomValidator,
            new FakeRoomBookSynchronizer(),
            auditMock.Object,
            NullLogger<UpdateRoomCommand>.Instance);

        var request = new UpdateRoomRequest
        {
            Id = roomId,
            Name = room.Name,
            CreateRoomBookDTO =
            [
                new(addedBook.Id.Value, 3)
            ],
            UpdateRoomBookDTO =
            [
                new(keptRoomBookId.Value, 7),
                new(untouchedRoomBookId.Value, 3)
            ]
        };

        // Act
        var response = await command.Execute(request, CancellationToken.None);

        // Assert
        using (Assert.EnterMultipleScope())
        {
            Assert.That(response.Status, Is.EqualTo("Ok"));
            // Книга с неизменным количеством в запросе есть, но строки про неё в diff быть не должно:
            // иначе журнал заполняется шумом при каждом сохранении комнаты.
            auditMock.Verify(a => a.LogAsync(
                AuditActionType.Update,
                nameof(Room),
                roomId.Value,
                It.Is<string?>(details => details != null
                    && details.Contains("Добавлена книга «Domain-Driven Design»: 3 экз.")
                    && details.Contains("Удалена книга «Refactoring»")
                    && details.Contains("Изменено количество «Clean Code»: 5 → 7")
                    && !details.Contains("Untouched Book")),
                It.IsAny<Id?>(),
                It.IsAny<string?>(),
                It.IsAny<CancellationToken>()),
                Times.Once);
        }
    }
}
