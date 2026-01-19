using InventoryService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InventoryService.Infrastructure.Data.Configurations;

public class StockReservationConfiguration : IEntityTypeConfiguration<StockReservation>
{
    public void Configure(EntityTypeBuilder<StockReservation> builder)
    {
        builder.ToTable("StockReservations");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.InventoryItemId)
            .IsRequired();

        builder.Property(x => x.Quantity)
            .IsRequired();

        builder.Property(x => x.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(x => x.CartId)
            .HasMaxLength(100);

        builder.Property(x => x.SessionId)
            .HasMaxLength(100);

        builder.Property(x => x.Reason)
            .HasMaxLength(500);

        builder.Property(x => x.ReleaseReason)
            .HasMaxLength(500);

        builder.Property(x => x.IdempotencyKey)
            .HasMaxLength(100);

        builder.Property(x => x.CorrelationId)
            .HasMaxLength(100);

        builder.Property(x => x.CreatedAt)
            .IsRequired();

        builder.Property(x => x.ExpiresAt)
            .IsRequired();

        // Indexes
        builder.HasIndex(x => x.InventoryItemId)
            .HasDatabaseName("IX_StockReservations_InventoryItemId");

        builder.HasIndex(x => x.Status)
            .HasDatabaseName("IX_StockReservations_Status");

        builder.HasIndex(x => x.ExpiresAt)
            .HasDatabaseName("IX_StockReservations_ExpiresAt");

        builder.HasIndex(x => new { x.Status, x.ExpiresAt })
            .HasDatabaseName("IX_StockReservations_Status_ExpiresAt");

        builder.HasIndex(x => x.CartId)
            .HasDatabaseName("IX_StockReservations_CartId");

        builder.HasIndex(x => x.UserId)
            .HasDatabaseName("IX_StockReservations_UserId");

        builder.HasIndex(x => x.IdempotencyKey)
            .IsUnique()
            .HasFilter("[IdempotencyKey] IS NOT NULL")
            .HasDatabaseName("IX_StockReservations_IdempotencyKey");

        builder.HasIndex(x => x.CorrelationId)
            .HasDatabaseName("IX_StockReservations_CorrelationId");
    }
}