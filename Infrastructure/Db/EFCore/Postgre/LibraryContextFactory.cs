using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace LibApp.Infrastructure.Db.EFCore.Postgre;

/// <summary>
/// Фабрика DbContext для инструментов EF Core (миграции) при дизайн-тайме.
/// Подключение берётся из env-переменной ConnectionStrings__DefaultConnection.
/// </summary>
public class LibraryContextFactory : IDesignTimeDbContextFactory<LibraryContext>
{
    public LibraryContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
                               ?? "Host=127.0.0.1;Port=5434;Database=libapp;Username=postgres;Password=postgres";

        var options = new DbContextOptionsBuilder<LibraryContext>()
            .UseNpgsql(connectionString)
            .Options;

        return new LibraryContext(options);
    }
}
