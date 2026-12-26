using LibApp.Application.Commands.Entities.BorrowRequests;
using LibApp.Application.Commands.Reports;
using LibApp.Core.DTO.Borrowing;
using LibApp.Core.Entities;
using LibApp.Core.Enums;
using LibApp.Core.Exceptions;
using LibApp.Core.Records;
using LibApp.Core.Requests.Borrowing;
using LibApp.Core.Requests.Reports;
using LibApp.Core.Responses.Borrowing;
using LibApp.Infrastructure.Db.EFCore.Postgre;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LibApp.IntegrationTests;

/// <summary>
/// Интеграционные тесты на реальном EF Core + PostgreSQL через WebApplicationFactory:
/// проверяют SQL-трансляцию, конвертеры UTC, ограничения БД и фиксацию аудита,
/// которые не видны на FakeRepository в памяти.
/// </summary>
[TestFixture]
public class RealEfIntegrationTests
{
    private const string TruncateSql = """
        TRUNCATE TABLE
            library."DiscardedBooks",
            library."PenaltyPayment",
            library."UserRoomBook",
            library."BorrowRequest",
            library."RoomBook",
            library."BookImage",
            library."Book",
            library."Room",
            library."AuditLog",
            library."User"
        RESTART IDENTITY CASCADE;
        """;

    private PostgresTestDatabase? _database;
    private ApiFactory? _factory;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        _database = await PostgresTestDatabase.TryCreateAsync();
        if (_database is null)
        {
            Assert.Ignore(
                $"Интеграционные тесты требуют PostgreSQL. Задайте {PostgresTestDatabase.ConnectionEnvVar} " +
                "(например, Host=127.0.0.1;Port=5434;Database=postgres;Username=postgres;Password=...).");
        }

        _factory = new ApiFactory(_database!.ConnectionString);
        // Первый клиент поднимает хост: применяются миграции во временной БД.
        using var client = _factory.CreateClient();
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
    {
        _factory?.Dispose();
        if (_database is not null)
            await _database.DisposeAsync();
    }

    [SetUp]
    public async Task SetUp()
    {
        if (_factory is null)
            return;

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibraryContext>();
        await db.Database.ExecuteSqlRawAsync(TruncateSql);
    }

    private static User NewUser(string lastName, string email, UserRole role = UserRole.Reader) => new()
    {
        Id = new Id(Guid.NewGuid()),
        LastName = lastName,
        FirstName = "Иван",
        MiddleName = "Иванович",
        Email = email,
        PasswordHash = "integration-test-hash",
        ContactInfo = string.Empty,
        Role = role,
        SubscriptionStatus = SubscriptionStatus.Active
    };

    private static Book NewBook(string title) => new()
    {
        Id = new Id(Guid.NewGuid()),
        Title = title,
        Author = "Тестовый автор",
        Year = 2020,
        Publisher = "Тестовое издательство",
        Genre = "Тестовый жанр",
        Description = string.Empty
    };

    private static Room NewRoom() => new()
    {
        Id = new Id(Guid.NewGuid()),
        Name = "Читальный зал"
    };

    private static BorrowRequest NewPendingRequest(User user, RoomBook roomBook, DateTime createdAtUtc) => new()
    {
        Id = new Id(Guid.NewGuid()),
        UserId = user.Id,
        User = user,
        RoomBookId = roomBook.Id,
        RoomBook = roomBook,
        Status = BorrowRequestStatus.Pending,
        CreatedAt = createdAtUtc
    };

    private static DateTime Utc(int year, int month, int day, int hour = 0, int minute = 0, int second = 0)
        => new(year, month, day, hour, minute, second, DateTimeKind.Utc);

    [Test]
    public async Task Approve_ReservesCopy_AndPersistsAudit_OnRealEf()
    {
        // Arrange: 3 экземпляра, 1 уже выдан. Три заявки — хватит только на две брони.
        var admin = NewUser("Администратор", "admin@it.local", UserRole.Admin);
        var readers = Enumerable.Range(1, 3)
            .Select(i => NewUser($"Читатель{i}", $"reader{i}@it.local"))
            .ToArray();
        var book = NewBook("Алгебра");
        var room = NewRoom();
        var roomBook = new RoomBook
        {
            Id = new Id(Guid.NewGuid()),
            BookCount = 3,
            BorrowedCount = 1,
            ReservedCount = 0,
            Book = book,
            BookId = book.Id,
            Room = room,
            RoomId = room.Id
        };
        var requests = readers
            .Select(r => NewPendingRequest(r, roomBook, Utc(2026, 3, 1)))
            .ToArray();

        using (var scope = _factory!.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LibraryContext>();
            db.Add(admin);
            db.AddRange(readers);
            db.Add(roomBook);
            db.AddRange(requests);
            await db.SaveChangesAsync();
        }

        _factory!.CurrentUser.LibraryUserId = admin.Id;
        _factory.CurrentUser.FullName = admin.FullName;
        _factory.CurrentUser.Email = admin.Email;
        _factory.CurrentUser.Role = admin.Role;

        // Act: одобряем первую заявку.
        using (var scope = _factory.Services.CreateScope())
        {
            var command = scope.ServiceProvider.GetRequiredService<ApproveBorrowRequestCommand>();
            var response = await command.Execute(
                new ApproveBorrowRequest { BorrowRequestId = requests[0].Id.Value }, CancellationToken.None);

            Assert.That(response.Status, Is.EqualTo("Ok"));
        }

        // Assert: ReservedCount вырос, AvailableCount его учитывает, аудит зафиксирован в БД.
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LibraryContext>();
            var storedRoomBook = await db.GetDbSet<RoomBook>().SingleAsync(x => x.Id == roomBook.Id);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(storedRoomBook.ReservedCount, Is.EqualTo(1));
                Assert.That(storedRoomBook.AvailableCount, Is.EqualTo(1));

                var audit = await db.GetDbSet<AuditLog>().SingleAsync(x =>
                    x.EntityId == requests[0].Id.Value && x.ActionType == AuditActionType.ApproveBorrowRequest);

                Assert.That(audit.EntityType, Is.EqualTo(nameof(BorrowRequest)));
                Assert.That(audit.UserId, Is.EqualTo(admin.Id));
                Assert.That(audit.UserName, Does.Contain("Администратор"));
                Assert.That(audit.Details, Does.Contain("Алгебра"));
            }
        }

        // Вторая бронь забирает последний свободный экземпляр.
        using (var scope = _factory.Services.CreateScope())
        {
            var command = scope.ServiceProvider.GetRequiredService<ApproveBorrowRequestCommand>();
            await command.Execute(
                new ApproveBorrowRequest { BorrowRequestId = requests[1].Id.Value }, CancellationToken.None);
        }

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LibraryContext>();
            var storedRoomBook = await db.GetDbSet<RoomBook>().SingleAsync(x => x.Id == roomBook.Id);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(storedRoomBook.ReservedCount, Is.EqualTo(2));
                Assert.That(storedRoomBook.AvailableCount, Is.EqualTo(0));
            }
        }

        // Третья заявка упирается в отсутствие свободных экземпляров (AvailableCount = 0).
        using (var scope = _factory.Services.CreateScope())
        {
            var command = scope.ServiceProvider.GetRequiredService<ApproveBorrowRequestCommand>();

            var ex = await Assert.ThrowsAsync<LibValidationException>(() => command.Execute(
                new ApproveBorrowRequest { BorrowRequestId = requests[2].Id.Value }, CancellationToken.None));
            Assert.That(ex.ExceptionDetails, Has.Member("Нет доступных экземпляров для брони"));
        }

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LibraryContext>();
            var storedRoomBook = await db.GetDbSet<RoomBook>().SingleAsync(x => x.Id == roomBook.Id);
            var third = await db.GetDbSet<BorrowRequest>().SingleAsync(x => x.Id == requests[2].Id);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(storedRoomBook.ReservedCount, Is.EqualTo(2));
                Assert.That(third.Status, Is.EqualTo(BorrowRequestStatus.Pending));
            }
        }
    }

    [Test]
    public async Task Reports_IncludeLastDayOfPeriod_AndExcludeNextDay_OnRealEf()
    {
        // Arrange: выдача в последнюю секунду января и выдача в первые сутки февраля.
        var reader = NewUser("Иванов", "ivanov@it.local");
        var book = NewBook("Январская книга");
        var room = NewRoom();
        var roomBook = new RoomBook
        {
            Id = new Id(Guid.NewGuid()),
            BookCount = 5,
            BorrowedCount = 2,
            ReservedCount = 0,
            Book = book,
            BookId = book.Id,
            Room = room,
            RoomId = room.Id
        };
        var januaryBorrow = new UserRoomBook
        {
            Id = new Id(Guid.NewGuid()),
            User = reader,
            UserId = reader.Id,
            RoomBook = roomBook,
            RoomBookId = roomBook.Id,
            BorrowDate = Utc(2026, 1, 31, 23, 59, 59),
            Deadline = Utc(2026, 2, 14)
        };
        var februaryBorrow = new UserRoomBook
        {
            Id = new Id(Guid.NewGuid()),
            User = reader,
            UserId = reader.Id,
            RoomBook = roomBook,
            RoomBookId = roomBook.Id,
            BorrowDate = Utc(2026, 2, 1),
            Deadline = Utc(2026, 2, 15)
        };

        using (var scope = _factory!.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LibraryContext>();
            db.Add(reader);
            db.Add(roomBook);
            db.AddRange(januaryBorrow, februaryBorrow);
            await db.SaveChangesAsync();
        }

        // Даты приходят из UI без Kind — команды сами приводят их к UTC и расширяют ToDate до конца суток.
        var januaryFrom = new DateTime(2026, 1, 1);
        var januaryTo = new DateTime(2026, 1, 31);

        // Act: «Популярные книги» и «Активность пользователей» за январь.
        using (var scope = _factory.Services.CreateScope())
        {
            var popular = scope.ServiceProvider.GetRequiredService<GetPopularBooksReportCommand>();
            var popularResponse = await popular.Execute(
                new GetPopularBooksRequest { FromDate = januaryFrom, ToDate = januaryTo },
                CancellationToken.None);

            var activity = scope.ServiceProvider.GetRequiredService<GetUserActivityReportCommand>();
            var activityResponse = await activity.Execute(
                new GetUserActivityRequest { FromDate = januaryFrom, ToDate = januaryTo },
                CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                var popularRow = popularResponse.Data.Single();
                Assert.That(popularRow.BookId, Is.EqualTo(book.Id.Value));
                Assert.That(popularRow.TotalBorrowedCount, Is.EqualTo(1));
                Assert.That(popularRow.CurrentBorrowedCount, Is.EqualTo(1));

                var activityRow = activityResponse.Data.Single();
                Assert.That(activityRow.UserId, Is.EqualTo(reader.Id.Value));
                Assert.That(activityRow.TotalBorrowedCount, Is.EqualTo(1));
                Assert.That(activityRow.CurrentBorrowedCount, Is.EqualTo(1));
            }
        }

        // Контроль: за январь–февраль обе выдачи попадают в отчёт.
        using (var scope = _factory.Services.CreateScope())
        {
            var popular = scope.ServiceProvider.GetRequiredService<GetPopularBooksReportCommand>();
            var response = await popular.Execute(
                new GetPopularBooksRequest
                {
                    FromDate = januaryFrom,
                    ToDate = new DateTime(2026, 2, 28)
                },
                CancellationToken.None);

            Assert.That(response.Data.Single().TotalBorrowedCount, Is.EqualTo(2));
        }
    }

    [Test]
    public async Task GetBorrowRequests_FiltersSearchSortsAndPages_InSql()
    {
        // Arrange: 25 ожидающих заявок с разным временем создания и одна отклонённая.
        var book = NewBook("Алгебра");
        var room = NewRoom();
        var roomBook = new RoomBook
        {
            Id = new Id(Guid.NewGuid()),
            BookCount = 100,
            BorrowedCount = 0,
            ReservedCount = 0,
            Book = book,
            BookId = book.Id,
            Room = room,
            RoomId = room.Id
        };

        var pendingUsers = new List<User>();
        var pendingRequests = new List<BorrowRequest>();
        for (var i = 1; i <= 25; i++)
        {
            var user = NewUser($"Читатель{i:00}", $"reader{i:00}@it.local");
            pendingUsers.Add(user);
            pendingRequests.Add(NewPendingRequest(user, roomBook, Utc(2026, 3, 1).AddHours(i)));
        }

        var rejectedUser = NewUser("Отклонённый", "rejected@it.local");
        var rejectedRequest = new BorrowRequest
        {
            Id = new Id(Guid.NewGuid()),
            UserId = rejectedUser.Id,
            User = rejectedUser,
            RoomBookId = roomBook.Id,
            RoomBook = roomBook,
            Status = BorrowRequestStatus.Rejected,
            CreatedAt = Utc(2026, 3, 2),
            ProcessedAt = Utc(2026, 3, 2),
            Comment = "Нет в наличии"
        };

        using (var scope = _factory!.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LibraryContext>();
            db.AddRange(pendingUsers);
            db.Add(rejectedUser);
            db.Add(roomBook);
            db.AddRange(pendingRequests);
            db.Add(rejectedRequest);
            await db.SaveChangesAsync();
        }

        // Act 1: фильтр по enum-статусу, сортировка по CreatedAt и вторая страница.
        BorrowRequestResponse page;
        using (var scope = _factory.Services.CreateScope())
        {
            var command = scope.ServiceProvider.GetRequiredService<GetBorrowRequestsCommand>();
            page = await command.Execute(new GetBorrowRequestsRequest
            {
                Status = BorrowRequestStatus.Pending,
                SortBy = "created",
                SortDescending = true,
                PageNumber = 2,
                PageSize = 10
            }, CancellationToken.None);
        }

        // Assert 1: TotalCount считает все 25 ожидающих (отклонённая отсечена в SQL),
        // на странице — записи с 15-й по 6-ю по убыванию CreatedAt.
        using (Assert.EnterMultipleScope())
        {
            Assert.That(page.TotalCount, Is.EqualTo(25));
            Assert.That(page.Data, Has.Length.EqualTo(10));

            var first = page.Data[0];
            Assert.That(first.UserFullName, Is.EqualTo("Читатель15 Иван Иванович"));
            Assert.That(first.Status, Is.EqualTo(BorrowRequestStatus.Pending));
            Assert.That(first.BookTitle, Is.EqualTo("Алгебра"));
            Assert.That(first.RoomName, Is.EqualTo("Читальный зал"));
            Assert.That(first.CreatedAt, Is.EqualTo(Utc(2026, 3, 1).AddHours(15)));

            var last = page.Data[9];
            Assert.That(last.UserFullName, Is.EqualTo("Читатель06 Иван Иванович"));
            Assert.That(last.CreatedAt, Is.EqualTo(Utc(2026, 3, 1).AddHours(6)));
        }

        // Act 2: общий поиск DataGrid по читателю (нижний регистр запроса, SQL LIKE/strpos).
        BorrowRequestResponse found;
        using (var scope = _factory.Services.CreateScope())
        {
            var command = scope.ServiceProvider.GetRequiredService<GetBorrowRequestsCommand>();
            found = await command.Execute(new GetBorrowRequestsRequest
            {
                Status = BorrowRequestStatus.Pending,
                Query = "читатель17"
            }, CancellationToken.None);
        }

        // Assert 2
        using (Assert.EnterMultipleScope())
        {
            Assert.That(found.TotalCount, Is.EqualTo(1));
            var row = found.Data.Single();
            Assert.That(row.UserFullName, Is.EqualTo("Читатель17 Иван Иванович"));
            Assert.That(row.CreatedAt, Is.EqualTo(Utc(2026, 3, 1).AddHours(17)));
        }
    }
}
