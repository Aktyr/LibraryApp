namespace LibApp.Infrastructure.Db.EFCore.Configuration;

public class ServiceLeaderConfiguration : IEntityTypeConfiguration<ServiceLeader>
{
    public void Configure(EntityTypeBuilder<ServiceLeader> builder)
    {
        builder.HasKey(sl => sl.Id);

        builder.Property(sl => sl.ServiceName)
               .IsRequired()
               .HasMaxLength(100);

        builder.Property(sl => sl.LockedAt)
               .IsRequired();

        builder.Property(sl => sl.LockedBy)
               .HasMaxLength(200);

        // Уникальность по имени сервиса — одна блокировка на сервис
        builder.HasIndex(sl => sl.ServiceName)
               .IsUnique();

        // Начальная строка для лидера: Id фиксированный, создаётся при первом захвате
        builder.HasData(new ServiceLeader
        {
            Id = new Id(Guid.Parse("00000000-0000-0000-0000-000000000001")),
            ServiceName = "DeadlineCheckService",
            LockedAt = DateTime.MinValue,
            LockedBy = null
        },
        new ServiceLeader
        {
            Id = new Id(Guid.Parse("00000000-0000-0000-0000-000000000002")),
            ServiceName = "ExpireBorrowRequestsService",
            LockedAt = DateTime.MinValue,
            LockedBy = null
        });
    }
}
