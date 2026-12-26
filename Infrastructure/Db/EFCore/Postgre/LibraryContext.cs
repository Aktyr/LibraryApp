namespace LibApp.Infrastructure.Db.EFCore.Postgre;

public class LibraryContext : DbContext
{
    public LibraryContext(DbContextOptions<LibraryContext> options) : base(options) { }

    public DbSet<T> GetDbSet<T>() where T : class, IEntity => Set<T>();
    public DbSet<DiscardedBook> DiscardedBooks => Set<DiscardedBook>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();


    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<Id>().HaveConversion<IdValueConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("library");
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
    }
}