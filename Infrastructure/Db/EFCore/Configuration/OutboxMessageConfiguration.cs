namespace LibApp.Infrastructure.Db.EFCore.Configuration;

public class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.EmailTo)
               .IsRequired()
               .HasMaxLength(256);

        builder.Property(x => x.Subject)
               .IsRequired()
               .HasMaxLength(256);

        builder.Property(x => x.Body)
               .IsRequired();

        builder.Property(x => x.MessageType)
               .IsRequired()
               .HasMaxLength(64);

        builder.Property(x => x.Status)
               .IsRequired()
               .HasConversion<string>();

        builder.Property(x => x.CreatedAt)
            .HasConversion<DateTimeToUtcConverter>();

        builder.Property(x => x.ProcessedAt)
            .HasConversion<DateTimeToUtcConverter>();

        builder.Property(x => x.NextAttemptAt)
            .HasConversion<DateTimeToUtcConverter>();

        // Индексы для EmailOutboxWorker: выбор pending-сообщений, готовых к отправке.
        builder.HasIndex(x => new { x.Status, x.NextAttemptAt });
        builder.HasIndex(x => x.CreatedAt);
    }
}
