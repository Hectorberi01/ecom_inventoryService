using InventoryService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InventoryService.Infrastructure.Data.Configurations;

public class InventoryMovementConfiguration : IEntityTypeConfiguration<InventoryMovement>
{
    public void Configure(EntityTypeBuilder<InventoryMovement> builder)
    {
        builder.ToTable("InventoryMovements");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.InventoryItemId)
            .IsRequired();

        builder.Property(x => x.Type)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(x => x.Quantity)
            .IsRequired();

        builder.Property(x => x.AvailableQuantityAfter)
            .IsRequired();

        builder.Property(x => x.ReservedQuantityAfter)
            .IsRequired();

        builder.Property(x => x.ReferenceType)
            .HasMaxLength(50);

        builder.Property(x => x.Reason)
            .HasMaxLength(500);

        builder.Property(x => x.CreatedAt)
            .IsRequired();

        // Indexes for audit queries
        builder.HasIndex(x => x.InventoryItemId)
            .HasDatabaseName("IX_InventoryMovements_InventoryItemId");

        builder.HasIndex(x => x.Type)
            .HasDatabaseName("IX_InventoryMovements_Type");

        builder.HasIndex(x => x.CreatedAt)
            .HasDatabaseName("IX_InventoryMovements_CreatedAt");

        builder.HasIndex(x => new { x.InventoryItemId, x.CreatedAt })
            .HasDatabaseName("IX_InventoryMovements_Item_CreatedAt");

        builder.HasIndex(x => x.ReferenceId)
            .HasDatabaseName("IX_InventoryMovements_ReferenceId");
    }
}