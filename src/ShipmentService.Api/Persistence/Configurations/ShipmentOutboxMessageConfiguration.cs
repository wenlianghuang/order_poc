using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ShipmentService.Outbox;

namespace ShipmentService.Persistence.Configurations;

public sealed class ShipmentOutboxMessageConfiguration : IEntityTypeConfiguration<ShipmentOutboxMessage>
{
    public void Configure(EntityTypeBuilder<ShipmentOutboxMessage> builder)
    {
        builder.ToTable("outbox_messages");

        builder.HasKey(message => message.Id);

        builder.Property(message => message.Id)
            .HasColumnName("id");

        builder.Property(message => message.Type)
            .HasColumnName("type")
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(message => message.Payload)
            .HasColumnName("payload")
            .HasMaxLength(2000)
            .IsRequired();

        builder.Property(message => message.CreatedAtUtc)
            .HasColumnName("created_at_utc");

        builder.Property(message => message.AvailableAtUtc)
            .HasColumnName("available_at_utc");

        builder.Property(message => message.AttemptCount)
            .HasColumnName("attempt_count");

        builder.Property(message => message.LastError)
            .HasColumnName("last_error")
            .HasMaxLength(OutboxRetry.LastErrorMaxLength);

        builder.Property(message => message.ProcessedAtUtc)
            .HasColumnName("processed_at_utc");

        builder.Property(message => message.DeadLetteredAtUtc)
            .HasColumnName("dead_lettered_at_utc");

        builder.HasIndex(message => new { message.AvailableAtUtc, message.CreatedAtUtc })
            .HasDatabaseName("ix_outbox_messages_pending")
            .HasFilter("processed_at_utc IS NULL AND dead_lettered_at_utc IS NULL");
    }
}
