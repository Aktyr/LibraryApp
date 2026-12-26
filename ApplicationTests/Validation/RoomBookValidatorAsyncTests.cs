using LibApp.Core.Policies;

namespace LibApp.ApplicationTests.Validation;

[TestFixture]
public class RoomBookValidatorAsyncTests
{
    private static IEnumerable<PolicyErrorCode> ErrorCodes(ValidationResponse response)
        => response.PolicyErrors.Select(e => e.Code);

    [Test]
    public async Task ValidateAsync_WithValidData_ReturnsValid()
    {
        // Arrange
        var validator = new RoomBookValidatorAsync();
        var roomBook = new RoomBook
        {
            Id = new Id(Guid.NewGuid()),
            BookCount = 10,
            Room = new Room { Id = new Id(Guid.NewGuid()), Name = "Test Room" },
            Book = new Book { Id = new Id(Guid.NewGuid()), Title = "Test Book" }
        };

        // Act
        var result = await validator.ValidateAsync(roomBook);

        Assert.Multiple(() =>
        {
            // Assert
            Assert.That(result.IsValid, Is.True);
            Assert.That(result.Errors, Is.Empty);
        });
    }

    [Test]
    public async Task ValidateAsync_WhenBookCountIsNegative_ReturnsError()
    {
        // Arrange
        var validator = new RoomBookValidatorAsync();
        var roomBook = new RoomBook
        {
            Id = new Id(Guid.NewGuid()),
            BookCount = -1,
            Room = new Room { Id = new Id(Guid.NewGuid()) },
            Book = new Book { Id = new Id(Guid.NewGuid()) }
        };

        // Act
        var result = await validator.ValidateAsync(roomBook);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(ErrorCodes(result), Has.Member(PolicyErrorCode.RoomBookCountNegative));
        });
    }

    [Test]
    public async Task ValidateAsync_WhenRoomIsNull_ReturnsError()
    {
        // Arrange
        var validator = new RoomBookValidatorAsync();
        var roomBook = new RoomBook
        {
            Id = new Id(Guid.NewGuid()),
            BookCount = 10,
            Room = null!,
            Book = new Book { Id = new Id(Guid.NewGuid()) }
        };

        // Act
        var result = await validator.ValidateAsync(roomBook);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(ErrorCodes(result), Has.Member(PolicyErrorCode.RoomRequired));
        });
    }

    [Test]
    public async Task ValidateAsync_WhenBookIsNull_ReturnsError()
    {
        // Arrange
        var validator = new RoomBookValidatorAsync();
        var roomBook = new RoomBook
        {
            Id = new Id(Guid.NewGuid()),
            BookCount = 10,
            Room = new Room { Id = new Id(Guid.NewGuid()) },
            Book = null!
        };

        // Act
        var result = await validator.ValidateAsync(roomBook);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(ErrorCodes(result), Has.Member(PolicyErrorCode.BookRequired));
        });
    }
}