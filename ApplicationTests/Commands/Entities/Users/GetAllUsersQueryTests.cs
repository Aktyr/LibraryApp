namespace LibApp.ApplicationTests.Commands.Entities.Users;

[TestFixture]
public class GetAllUsersQueryTests
{
    private static IConverter<User, UserDTO> Converter => new UserDTOConverter();

    [Test]
    public async Task Execute_GetAllUsersFromEmptyRepository_ReturnsEmptyArray()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var userRepo = (FakeRepository<User>)unitOfWork.GetRepository<User>(); // Пустой репозиторий
        var getAllUsersQuery = new GetAllUsersCommand(unitOfWork, Converter);
        var request = new GetUsersRequest();

        // Act
        var result = await getAllUsersQuery.Execute(request, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result, Is.Not.Null);
            Assert.That(result.Status, Is.EqualTo("Ok"));
            Assert.That(result.Message, Is.EqualTo("Found 0 users. Total: 0."));
            Assert.That(result.Users, Is.Not.Null);
            Assert.That(result.Users, Is.Empty);
        });
    }

    [Test]
    public async Task Execute_GetAllUsers_ReturnsAllUsers()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var userRepo = (FakeRepository<User>)unitOfWork.GetRepository<User>();
        var users = new Bogus.Faker<User>()
            .RuleFor(x => x.Id, f => new Id(Guid.NewGuid()))
            .RuleFor(x => x.LastName, f => f.Name.LastName())
            .RuleFor(x => x.FirstName, f => f.Name.FirstName())
            .RuleFor(x => x.MiddleName, f => f.Name.FirstName())
            .RuleFor(x => x.ContactInfo, f => f.Internet.Email())
            .RuleFor(x => x.RoomBooks, f => [])
            .Generate(15)
            .ToList();

        await userRepo.AddRangeAsync(users.AsEnumerable(), CancellationToken.None);

        var getAllUsersQuery = new GetAllUsersCommand(unitOfWork, Converter);
        var request = new GetUsersRequest();

        // Act
        var result = await getAllUsersQuery.Execute(request, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result, Is.Not.Null);
            Assert.That(result.Status, Is.EqualTo("Ok"));
            Assert.That(result.Users, Has.Length.EqualTo(15));
            Assert.That(result.Users.Select(u => u.Id), Is.EquivalentTo(users.Select(u => u.Id.Value)));
        });
    }

    [Test]
    public async Task Execute_GetAllUsers_ReturnsCorrectUserData()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var userRepo = (FakeRepository<User>)unitOfWork.GetRepository<User>();

        var user1 = new User
        {
            Id = new Id(Guid.NewGuid()),
            LastName = "Иванов",
            FirstName = "Иван",
            MiddleName = "Иванович",
            ContactInfo = "ivanov@example.com",
            RoomBooks = []
        };

        var user2 = new User
        {
            Id = new Id(Guid.NewGuid()),
            LastName = "Петрова",
            FirstName = "Анна",
            MiddleName = "", // Пустое отчество
            ContactInfo = "petrova@company.com",
            RoomBooks = []
        };

        await userRepo.AddRangeAsync([user1, user2], CancellationToken.None);

        var getAllUsersQuery = new GetAllUsersCommand(unitOfWork, Converter);
        var request = new GetUsersRequest();

        // Act
        var result = await getAllUsersQuery.Execute(request, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.Users, Has.Length.EqualTo(2));

            // Проверяем первого пользователя
            var resultUser1 = result.Users.FirstOrDefault(u => u.Id == user1.Id.Value);
            Assert.That(resultUser1, Is.Not.Null);
            Assert.That(resultUser1.LastName, Is.EqualTo("Иванов"));
            Assert.That(resultUser1.FirstName, Is.EqualTo("Иван"));
            Assert.That(resultUser1.MiddleName, Is.EqualTo("Иванович"));
            Assert.That(resultUser1.ContactInfo, Is.EqualTo("ivanov@example.com"));
            Assert.That(resultUser1.NearestReturnTimeSpan, Is.Null); // Нет взятых книг

            // Проверяем второго пользователя
            var resultUser2 = result.Users.FirstOrDefault(u => u.Id == user2.Id.Value);
            Assert.That(resultUser2, Is.Not.Null);
            Assert.That(resultUser2.LastName, Is.EqualTo("Петрова"));
            Assert.That(resultUser2.FirstName, Is.EqualTo("Анна"));
            Assert.That(resultUser2.MiddleName, Is.EqualTo(""));
            Assert.That(resultUser2.ContactInfo, Is.EqualTo("petrova@company.com"));
        });
    }

    [Test]
    public async Task Execute_GetAllUsersWithBorrowedBooks_CalculatesNearestReturnTimeSpan()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var userRepo = (FakeRepository<User>)unitOfWork.GetRepository<User>();

        var userId = new Id(Guid.NewGuid());
        var user = new User
        {
            Id = userId,
            LastName = "Сидоров",
            FirstName = "Алексей",
            MiddleName = "Владимирович",
            ContactInfo = "sidorov@test.ru",
            RoomBooks =
            [
                new() {
                Id = new Id(Guid.NewGuid()),
                BorrowDate = DateTime.UtcNow.AddDays(-10),
                Deadline = DateTime.UtcNow.AddDays(2), // Через 2 дня
                User = null,
                RoomBook = null
            },
            new() {
                Id = new Id(Guid.NewGuid()),
                BorrowDate = DateTime.UtcNow.AddDays(-5),
                Deadline = DateTime.UtcNow.AddDays(5), // Через 5 дней
                User = null,
                RoomBook = null
            },
            new() {
                Id = new Id(Guid.NewGuid()),
                BorrowDate = DateTime.UtcNow.AddDays(-3),
                Deadline = null, // Без дедлайна
                User = null,
                RoomBook = null
            }
            ]
        };

        await userRepo.AddRangeAsync([user], CancellationToken.None);

        var getAllUsersQuery = new GetAllUsersCommand(unitOfWork, Converter);
        var request = new GetUsersRequest();

        // Act
        var result = await getAllUsersQuery.Execute(request, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.Users, Has.Length.EqualTo(1));
            var resultUser = result.Users[0];

            Assert.That(resultUser.NearestReturnTimeSpan, Is.Not.Null);
            Assert.That(resultUser.NearestReturnTimeSpan!.Value.TotalDays, Is.EqualTo(2).Within(0.1));
        });
    }

    [Test]
    public async Task Execute_GetAllUsers_UsersAreSortedAsInRepository()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var userRepo = (FakeRepository<User>)unitOfWork.GetRepository<User>();

        var users = new List<User>
        {
            new() { Id = new Id(Guid.NewGuid()), LastName = "Абрамов", FirstName = "Алексей", ContactInfo = "a@test.ru" },
            new() { Id = new Id(Guid.NewGuid()), LastName = "Борисов", FirstName = "Борис", ContactInfo = "b@test.ru" },
            new() { Id = new Id(Guid.NewGuid()), LastName = "Васильев", FirstName = "Василий", ContactInfo = "c@test.ru" },
        };

        await userRepo.AddRangeAsync(users.AsEnumerable(), CancellationToken.None);

        var getAllUsersQuery = new GetAllUsersCommand(unitOfWork, Converter);
        var request = new GetUsersRequest();

        // Act
        var result = await getAllUsersQuery.Execute(request, CancellationToken.None);

        // Assert
        Assert.That(result.Users.Select(u => u.LastName),
            Is.EqualTo(new[] { "Абрамов", "Борисов", "Васильев" }));
    }

    [Test]
    public async Task Execute_GetAllUsers_UsesGetWithoutTrackingAsyncWithIncludes()
    {
        // Arrange
        var mockUserRepo = new Mock<IRepository<User>>();
        var users = new List<User>
    {
        new() { Id = new Id(Guid.NewGuid()), LastName = "Test", FirstName = "User", ContactInfo = "test@test.ru", RoomBooks = [] }
    };

        mockUserRepo.Setup(repo => repo.GetWithoutTrackingAsync(
                It.IsAny<Expression<Func<User, bool>>?>(),
                It.IsAny<Func<IQueryable<User>, IOrderedQueryable<User>>?>(),
                It.IsAny<int?>(),
                It.IsAny<int?>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<string[]>()))
            .ReturnsAsync(users);

        var mockUnitOfWork = new Mock<IUnitOfWork>();
        mockUnitOfWork.Setup(u => u.GetRepository<User>()).Returns(mockUserRepo.Object);

        var getAllUsersQuery = new GetAllUsersCommand(mockUnitOfWork.Object, Converter);
        var request = new GetUsersRequest();

        // Act
        var result = await getAllUsersQuery.Execute(request, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            mockUserRepo.Verify(repo => repo.GetWithoutTrackingAsync(
                It.IsAny<Expression<Func<User, bool>>?>(),
                It.IsAny<Func<IQueryable<User>, IOrderedQueryable<User>>?>(),
                It.IsAny<int?>(),
                It.IsAny<int?>(),
                It.IsAny<CancellationToken>(),
                It.Is<string[]>(paths => paths.Contains("RoomBooks"))),
                Times.Once);
            Assert.That(result.Users, Has.Length.EqualTo(1));
        });
    }

    [Test]
    public async Task Execute_GetAllUsers_HandlesCancellationToken()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var userRepo = (FakeRepository<User>)unitOfWork.GetRepository<User>();
        await userRepo.AddRangeAsync(new Bogus.Faker<User>()
            .RuleFor(x => x.Id, f => new Id(Guid.NewGuid()))
            .RuleFor(x => x.LastName, f => f.Name.LastName())
            .Generate(3)
            .AsEnumerable(), CancellationToken.None);

        var getAllUsersQuery = new GetAllUsersCommand(unitOfWork, Converter);
        var request = new GetUsersRequest();
        var cancellationToken = new CancellationToken();

        // Act
        var result = await getAllUsersQuery.Execute(request, cancellationToken);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result, Is.Not.Null);
            Assert.That(result.Users, Has.Length.EqualTo(3));
        });
    }

    [Test]
    public async Task Execute_GetAllUsers_ReturnsCorrectResponseType()
    {
        // Arrange
        var unitOfWork2 = new FakeUnitOfWork();
        var getAllUsersQuery = new GetAllUsersCommand(unitOfWork2, Converter);
        var request = new GetUsersRequest();

        // Act
        var result = await getAllUsersQuery.Execute(request, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result, Is.InstanceOf<UserResponse>());
            Assert.That(result, Is.TypeOf<UserResponse>());
        });
    }

    [Test]
    public async Task Execute_PagedRequest_ReturnsRequestedPageAndTotalCount()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var userRepo = (FakeRepository<User>)unitOfWork.GetRepository<User>();
        var users = new Bogus.Faker<User>()
            .RuleFor(x => x.Id, f => new Id(Guid.NewGuid()))
            .RuleFor(x => x.LastName, f => f.Name.LastName())
            .RuleFor(x => x.FirstName, f => f.Name.FirstName())
            .RuleFor(x => x.MiddleName, f => f.Name.FirstName())
            .RuleFor(x => x.ContactInfo, f => f.Internet.Email())
            .RuleFor(x => x.RoomBooks, f => [])
            .Generate(15);
        await userRepo.AddRangeAsync(users, CancellationToken.None);

        var getAllUsersQuery = new GetAllUsersCommand(unitOfWork, Converter);
        var request = new GetUsersRequest { PageNumber = 2, PageSize = 10 };

        // Act
        var result = await getAllUsersQuery.Execute(request, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.Users, Has.Length.EqualTo(5));
            Assert.That(result.TotalCount, Is.EqualTo(15));
            Assert.That(result.Message, Is.EqualTo("Found 5 users. Total: 15."));
        });
    }

    [Test]
    public async Task Execute_QueryFilter_ReturnsOnlyMatchingUsers()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var userRepo = (FakeRepository<User>)unitOfWork.GetRepository<User>();
        var users = new[]
        {
            NewUser("Иванов", "Иван", "ivanov@test.local"),
            NewUser("Петров", "Пётр", "petrov@test.local"),
            NewUser("Сидоров", "Сидор", "sidorov@test.local")
        };
        await userRepo.AddRangeAsync(users, CancellationToken.None);

        var getAllUsersQuery = new GetAllUsersCommand(unitOfWork, Converter);
        var request = new GetUsersRequest { Query = "ПЕТРОВ" };

        // Act
        var result = await getAllUsersQuery.Execute(request, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.Users, Has.Length.EqualTo(1));
            Assert.That(result.Users[0].LastName, Is.EqualTo("Петров"));
            Assert.That(result.TotalCount, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Execute_SortByNearestReturnAsc_DeadlinesFirstThenName()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var userRepo = (FakeRepository<User>)unitOfWork.GetRepository<User>();

        var now = DateTime.UtcNow;
        var noLoans = NewUser("Зайцев", "З", "z@test.ru"); // без активных выдач -> нет дедлайна
        var soon = NewUser("Смирнов", "С", "s@test.ru");
        soon.RoomBooks = [new UserRoomBook { Id = new Id(Guid.NewGuid()), Deadline = now.AddDays(5), ReturnDate = null }];
        var earlier = NewUser("Кузнецов", "К", "k@test.ru");
        earlier.RoomBooks = [new UserRoomBook { Id = new Id(Guid.NewGuid()), Deadline = now.AddDays(1), ReturnDate = null }];

        await userRepo.AddRangeAsync(new[] { noLoans, soon, earlier }, CancellationToken.None);

        var getAllUsersQuery = new GetAllUsersCommand(unitOfWork, Converter);
        var request = new GetUsersRequest { SortBy = "nearestReturn", SortDescending = false };

        // Act
        var result = await getAllUsersQuery.Execute(request, CancellationToken.None);

        // Assert
        // В LINQ-to-Objects null sorts first in ascending order
        Assert.That(result.Users.Select(u => u.LastName),
            Is.EqualTo(new[] { "Зайцев", "Кузнецов", "Смирнов" }));
    }

    [Test]
    public async Task Execute_SortByNearestReturnDesc_Reverse()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var userRepo = (FakeRepository<User>)unitOfWork.GetRepository<User>();

        var now = DateTime.UtcNow;
        var noLoans = NewUser("Зайцев", "З", "z@test.ru");
        var soon = NewUser("Смирнов", "С", "s@test.ru");
        soon.RoomBooks = [new UserRoomBook { Id = new Id(Guid.NewGuid()), Deadline = now.AddDays(5), ReturnDate = null }];
        var earlier = NewUser("Кузнецов", "К", "k@test.ru");
        earlier.RoomBooks = [new UserRoomBook { Id = new Id(Guid.NewGuid()), Deadline = now.AddDays(1), ReturnDate = null }];

        await userRepo.AddRangeAsync(new[] { noLoans, soon, earlier }, CancellationToken.None);

        var getAllUsersCommand = new GetAllUsersCommand(unitOfWork, Converter);
        var request = new GetUsersRequest { SortBy = "nearestReturn", SortDescending = true };

        // Act
        var result = await getAllUsersCommand.Execute(request, CancellationToken.None);

        // Assert
        // В LINQ-to-Objects null sorts last in descending order
        Assert.That(result.Users.Select(u => u.LastName),
            Is.EqualTo(new[] { "Смирнов", "Кузнецов", "Зайцев" }));
    }

    [Test]
    public async Task Execute_SortByActiveLoansAsc_CountFirst()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var userRepo = (FakeRepository<User>)unitOfWork.GetRepository<User>();

        var noLoans = NewUser("Нет", "А", "a@test.ru"); // active = 0
        var one = NewUser("Один", "Б", "b@test.ru");
        one.RoomBooks = [new UserRoomBook { Id = new Id(Guid.NewGuid()), Deadline = DateTime.UtcNow.AddDays(5), ReturnDate = null }];
        var two = NewUser("Два", "В", "c@test.ru");
        two.RoomBooks = [
            new UserRoomBook { Id = new Id(Guid.NewGuid()), Deadline = DateTime.UtcNow.AddDays(5), ReturnDate = null },
            new UserRoomBook { Id = new Id(Guid.NewGuid()), Deadline = DateTime.UtcNow.AddDays(5), ReturnDate = null }];

        await userRepo.AddRangeAsync(new[] { two, noLoans, one }, CancellationToken.None);

        var getAllUsersQuery = new GetAllUsersCommand(unitOfWork, Converter);
        var request = new GetUsersRequest { SortBy = "activeLoans", SortDescending = false };

        // Act
        var result = await getAllUsersQuery.Execute(request, CancellationToken.None);

        // Assert
        Assert.That(result.Users.Select(u => u.LastName),
            Is.EqualTo(new[] { "Нет", "Один", "Два" }));
    }

    [Test]
    public async Task Execute_SortByActiveLoansDesc_Reverse()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var userRepo = (FakeRepository<User>)unitOfWork.GetRepository<User>();

        var noLoans = NewUser("Нет", "А", "a@test.ru");
        var one = NewUser("Один", "Б", "b@test.ru");
        one.RoomBooks = [new UserRoomBook { Id = new Id(Guid.NewGuid()), Deadline = DateTime.UtcNow.AddDays(5), ReturnDate = null }];
        var two = NewUser("Два", "В", "c@test.ru");
        two.RoomBooks = [
            new UserRoomBook { Id = new Id(Guid.NewGuid()), Deadline = DateTime.UtcNow.AddDays(5), ReturnDate = null },
            new UserRoomBook { Id = new Id(Guid.NewGuid()), Deadline = DateTime.UtcNow.AddDays(5), ReturnDate = null }];

        await userRepo.AddRangeAsync(new[] { noLoans, one, two }, CancellationToken.None);

        var getAllUsersCommand = new GetAllUsersCommand(unitOfWork, Converter);
        var request = new GetUsersRequest { SortBy = "activeLoans", SortDescending = true };

        // Act
        var result = await getAllUsersCommand.Execute(request, CancellationToken.None);

        // Assert
        Assert.That(result.Users.Select(u => u.LastName),
            Is.EqualTo(new[] { "Два", "Один", "Нет" }));
    }

    private static User NewUser(string lastName, string firstName, string email) => new()
    {
        Id = new Id(Guid.NewGuid()),
        LastName = lastName,
        FirstName = firstName,
        MiddleName = "",
        Email = email,
        ContactInfo = email,
        RoomBooks = []
    };
}