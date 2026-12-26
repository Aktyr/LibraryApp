using LibApp.Application.Interfaces;
using LibApp.Core.Enums;
using LibApp.Core.Records;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Npgsql;
using WebAPI;

namespace LibApp.IntegrationTests;

/// <summary>
/// Подменный текущий пользователь для интеграционных тестов: команды берут
/// автора аудита из <see cref="ICurrentUserService"/>, а HTTP-контекста в тесте нет.
/// </summary>
public sealed class TestCurrentUserService : ICurrentUserService
{
    public Id? LibraryUserId { get; set; }
    public string? FullName { get; set; }
    public string? Email { get; set; }
    public UserRole? Role { get; set; }
}

/// <summary>
/// Реальный хост WebAPI (Program + DI + EF + миграции) с подменой строки
/// подключения на временную БД и отключёнными фоновыми сервисами.
/// </summary>
public sealed class ApiFactory(string connectionString) : WebApplicationFactory<Program>
{
    public TestCurrentUserService CurrentUser { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = connectionString,
                // Тестовый ключ подписи, не секрет: нужен только для валидации опций на старте.
                ["ApplicationSettings:Jwt:SecretKey"] = "integration-tests-only-secret-key-0123456789",
                ["ApplicationSettings:Notification:Enabled"] = "false"
            });
        });
        builder.ConfigureServices(services =>
        {
            // Фоновые циклы не должны трогать временную БД во время тестов.
            foreach (var descriptor in services.Where(d => d.ServiceType == typeof(IHostedService)).ToList())
                services.Remove(descriptor);

            services.RemoveAll<ICurrentUserService>();
            services.AddSingleton<ICurrentUserService>(CurrentUser);
        });
    }
}

/// <summary>
/// Временная БД PostgreSQL на тестовый прогон. Создаётся и удаляется через
/// служебное подключение из переменной окружения <see cref="ConnectionEnvVar"/>.
/// </summary>
public sealed class PostgresTestDatabase : IAsyncDisposable
{
    public const string ConnectionEnvVar = "LIBAPP_TEST_POSTGRES";

    private readonly string _adminConnectionString;

    public string DatabaseName { get; }
    public string ConnectionString { get; }

    private PostgresTestDatabase(string adminConnectionString, string databaseName, string connectionString)
    {
        _adminConnectionString = adminConnectionString;
        DatabaseName = databaseName;
        ConnectionString = connectionString;
    }

    public static async Task<PostgresTestDatabase?> TryCreateAsync()
    {
        var adminConnectionString = Environment.GetEnvironmentVariable(ConnectionEnvVar);
        if (string.IsNullOrWhiteSpace(adminConnectionString))
            return null;

        var databaseName = $"libapp_it_{Guid.NewGuid():N}";

        await using (var connection = new NpgsqlConnection(adminConnectionString))
        {
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand($"CREATE DATABASE \"{databaseName}\"", connection);
            await command.ExecuteNonQueryAsync();
        }

        var connectionString = new NpgsqlConnectionStringBuilder(adminConnectionString)
        {
            Database = databaseName
        }.ConnectionString;

        return new PostgresTestDatabase(adminConnectionString, databaseName, connectionString);
    }

    public async ValueTask DisposeAsync()
    {
        NpgsqlConnection.ClearAllPools();

        await using var connection = new NpgsqlConnection(_adminConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            $"DROP DATABASE IF EXISTS \"{DatabaseName}\" WITH (FORCE)", connection);
        await command.ExecuteNonQueryAsync();
    }
}
