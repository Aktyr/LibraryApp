namespace LibApp.ApplicationTests.Validation;

using LibApp.Core.DTO.Entities;

[TestFixture]
public class RoomBookSynchronizationValidatorTests
{
    private static RoomBookSynchronizationValidator CreateValidator() => new();

    [Test]
    public async Task ValidateAsync_WhenRoomIsNull_ReturnsError()
    {
        // Arrange
        var validator = CreateValidator();
        var existing = new List<RoomBook>();

        // Act
        var result = await validator.ValidateAsync(null!, [], [], existing);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Errors, Contains.Item("Комната не может быть null"));
        });
    }

    [Test]
    public async Task ValidateAsync_WhenCreateDtoHasNegativeBookCount_ReturnsError()
    {
        // Arrange
        var validator = CreateValidator();
        var room = new Room { Id = new Id(Guid.NewGuid()), Name = "Test" };
        var createDtos = new List<CreateRoomBookDTO>
        {
            new(Guid.NewGuid(), -5)
        };
        var existing = new List<RoomBook>();

        // Act
        var result = await validator.ValidateAsync(room, createDtos, [], existing);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Errors, Contains.Item("Количество книг не может быть отрицательным (BookId: " + createDtos[0].BookId + ")"));
        });
    }

    [Test]
    public async Task ValidateAsync_WhenUpdateDtoHasNegativeBookCount_ReturnsError()
    {
        // Arrange
        var validator = CreateValidator();
        var room = new Room { Id = new Id(Guid.NewGuid()), Name = "Test" };
        var updateDtos = new List<UpdateRoomBookDTO>
        {
            new(Guid.NewGuid(), -5)
        };
        var existing = new List<RoomBook>();

        // Act
        var result = await validator.ValidateAsync(room, [], updateDtos, existing);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Errors, Contains.Item("Количество книг не может быть отрицательным (Id: " + updateDtos[0].Id + ")"));
        });
    }

    [Test]
    public async Task ValidateAsync_WhenDuplicateBookIdsInCreateDtos_ReturnsError()
    {
        // Arrange
        var validator = CreateValidator();
        var room = new Room { Id = new Id(Guid.NewGuid()), Name = "Test" };
        var bookId = Guid.NewGuid();
        var createDtos = new List<CreateRoomBookDTO>
        {
            new(bookId, 5),
            new(bookId, 3)
        };
        var existing = new List<RoomBook>();

        // Act
        var result = await validator.ValidateAsync(room, createDtos, [], existing);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Errors, Contains.Item($"Книга с Id {bookId} указана несколько раз в списке новых записей"));
        });
    }

    [Test]
    public async Task ValidateAsync_WhenUpdatingExistingRoomBookWithBookCountLessThanBorrowedCount_ReturnsError()
    {
        // Arrange
        var validator = CreateValidator();
        var roomId = new Id(Guid.NewGuid());
        var bookId = Guid.NewGuid();
        var existingRoomBookId = Guid.NewGuid();

        var existing = new List<RoomBook>
        {
            new()
            {
                Id = new Id(existingRoomBookId),
                Book = new Book { Id = new Id(bookId) },
                Room = new Room { Id = roomId },
                BookCount = 10,
                BorrowedCount = 7
            }
        };

        var updateDtos = new List<UpdateRoomBookDTO>
        {
            new(existingRoomBookId, 5)
        };

        // Act
        var result = await validator.ValidateAsync(new Room { Id = roomId, Name = "Test" }, [], updateDtos, existing);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.PolicyErrors.Select(e => e.Code),
                Has.Member(PolicyErrorCode.RoomBookCountLessThanBorrowedAndReserved));
        });
    }

    [Test]
    public async Task ValidateAsync_WhenAddingNewBookThatAlreadyExistsInRoom_ReturnsError()
    {
        // Arrange
        var validator = CreateValidator();
        var roomId = new Id(Guid.NewGuid());
        var bookId = Guid.NewGuid();

        var existing = new List<RoomBook>
        {
            new()
            {
                Id = new Id(Guid.NewGuid()),
                Book = new Book { Id = new Id(bookId) },
                Room = new Room { Id = roomId },
                BookCount = 5,
                BorrowedCount = 0
            }
        };

        var createDtos = new List<CreateRoomBookDTO>
        {
            new(bookId, 3)
        };

        // Act
        var result = await validator.ValidateAsync(new Room { Id = roomId, Name = "Test" }, createDtos, [], existing);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Errors, Contains.Item($"Книга с Id {bookId} уже присутствует в комнате. Используйте существующую запись (укажите Id) для изменения количества."));
        });
    }

    [Test]
    public async Task ValidateAsync_WithValidData_ReturnsSuccess()
    {
        // Arrange
        var validator = CreateValidator();
        var roomId = new Id(Guid.NewGuid());
        var bookId1 = Guid.NewGuid();
        var bookId2 = Guid.NewGuid();

        var existing = new List<RoomBook>
        {
            new()
            {
                Id = new Id(Guid.NewGuid()),
                Book = new Book { Id = new Id(bookId1) },
                Room = new Room { Id = roomId },
                BookCount = 10,
                BorrowedCount = 3
            }
        };

        var createDtos = new List<CreateRoomBookDTO>
        {
            new(bookId2, 5)
        };
        var updateDtos = new List<UpdateRoomBookDTO>
        {
            new(existing[0].Id.Value, 12)
        };

        // Act
        var result = await validator.ValidateAsync(new Room { Id = roomId, Name = "Test" }, createDtos, updateDtos, existing);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsValid, Is.True);
            Assert.That(result.Errors, Is.Empty);
        });
    }
}
