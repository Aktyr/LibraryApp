using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using NUnit.Framework;
using LibApp.Infrastructure.DependencyInjection;

namespace LibApp.ApplicationTests.ArchitectureTests;

/// <summary>
/// Проверяет, что <see cref="DI.AddAllServices"/> собирает валидный DI-контейнер:
/// все транзиентные команды/сервисы разрешимы, scoped-сервисы не попадают в singletony,
/// нет отсутствующих регистраций.
///
/// Ловит регрессии этапа 5 (EmailNotificationService в командах, ISmtpClient в EmailOutboxWorker),
/// которые не отлавливаются юнит-тестами (там объекты собираются вручную, минуя DI).
/// </summary>
[TestFixture]
public class DependencyInjectionTests
{
    [Test]
    public void AddAllServices_BuildsWithoutErrors()
    {
        // Arrange: конфигурация, идентичная dev-среде (без реального подключения к БД).
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Port=5432;Database=libapp_test;Username=postgres;Password=postgres",
                ["Database:Provider"] = "Postgres",

                ["ApplicationSettings:Jwt:SecretKey"] = "test-secret-key-that-is-at-least-32-chars-long",
                ["ApplicationSettings:Jwt:Issuer"] = "LibraryApp",
                ["ApplicationSettings:Jwt:Audience"] = "LibraryApp",
                ["ApplicationSettings:Jwt:ExpiryMinutes"] = "60",

                ["ApplicationSettings:Borrowing:MaxBooksPerUser"] = "5",
                ["ApplicationSettings:Borrowing:MinBorrowDays"] = "1",
                ["ApplicationSettings:Borrowing:MaxBorrowDays"] = "30",
                ["ApplicationSettings:Borrowing:MaxExtendDeadlineDays"] = "14",
                ["ApplicationSettings:Borrowing:ReserveHoldHours"] = "48",
                ["ApplicationSettings:Borrowing:MaxActiveRequestsPerUser"] = "5",
                ["ApplicationSettings:Borrowing:ReserveExpiryCheckIntervalMinutes"] = "15",

                ["ApplicationSettings:Penalty:DailyRate"] = "10",
                ["ApplicationSettings:Penalty:MaxPenalty"] = "500",
                ["ApplicationSettings:Penalty:GracePeriodDays"] = "0",

                ["ApplicationSettings:Notification:SmtpServer"] = "smtp.test.com",
                ["ApplicationSettings:Notification:SmtpPort"] = "587",
                ["ApplicationSettings:Notification:SmtpUsername"] = "dev",
                ["ApplicationSettings:Notification:SmtpPassword"] = "dev",
                ["ApplicationSettings:Notification:FromEmail"] = "noreply@example.com",
                ["ApplicationSettings:Notification:Enabled"] = "true",
                ["ApplicationSettings:Notification:RequireTls"] = "false",

                ["ApplicationSettings:DeadlineCheck:ReturnReminderInDays"] = "3",
                ["ApplicationSettings:DeadlineCheck:CheckIntervalInHours"] = "24",
            })
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(config);
        services.AddLogging();
        services.AddAllServices();

        // Act & Assert: ValidateOnBuild ловит отсутствующие регистрации,
        // ValidateScopes — scoped-сервис в singletone (ISmtpClient в EmailOutboxWorker).
        var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        });

        Assert.That(provider, Is.Not.Null);

        // IHostedService — singleton. Разрешение из корня с ValidateScopes=true
        // ловит регрессию "scoped-сервис в конструкторе singletona"
        // (например, ISmtpClient в EmailOutboxWorker до исправления этапа 5).
        Assert.That(provider.GetService<IHostedService>(), Is.Not.Null);

        // INotificationService — scoped, разрешаем внутри scope.
        using var scope = provider.CreateScope();
        Assert.That(scope.ServiceProvider.GetService<INotificationService>(), Is.Not.Null);
    }
}
