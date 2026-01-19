using InventoryService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InventoryService.Infrastructure.Data.Configurations;

public class InventoryItemConfiguration : IEntityTypeConfiguration<InventoryItem>
{
    public void Configure(EntityTypeBuilder<InventoryItem> builder)
    {
        builder.ToTable("InventoryItems");

        builder.HasKey(x => x.Id);

        // Concurrency token for optimistic locking
        /*builder.Property(x => x.RowVersion)
            .IsRowVersion()
            .IsConcurrencyToken();*/

        // Stock Key Components - create composite index for uniqueness
        builder.Property(x => x.SellerId)
            .IsRequired();

        builder.Property(x => x.ProductId)
            .IsRequired();

        builder.Property(x => x.VariantId)
            .IsRequired(false);

        builder.Property(x => x.OptionsJson)
            .IsRequired()
            .HasDefaultValue("[]")
            .HasColumnType("nvarchar(max)");

        // Quantities
        builder.Property(x => x.AvailableQuantity)
            .IsRequired()
            .HasDefaultValue(0);

        builder.Property(x => x.ReservedQuantity)
            .IsRequired()
            .HasDefaultValue(0);

        builder.Property(x => x.MinimumThreshold)
            .IsRequired()
            .HasDefaultValue(5);
        
        builder.Property(x => x.ReorderQuantity)
            .IsRequired()
            .HasDefaultValue(0);

        // Status
        builder.Property(x => x.IsOutOfStock)
            .IsRequired()
            .HasDefaultValue(false);

        // Timestamps
        builder.Property(x => x.CreatedAt)
            .IsRequired();

        builder.Property(x => x.LastUpdatedAt)
            .IsRequired();

        // Composite unique index on stock key
        builder.HasIndex(x => new
            {
                x.SellerId,
                x.ProductId,
                x.VariantId,
                x.StockKeyHash
            })
            .IsUnique()
            .HasDatabaseName("IX_InventoryItems_StockKey");


        // Additional indexes for queries
        builder.HasIndex(x => x.SellerId)
            .HasDatabaseName("IX_InventoryItems_SellerId");

        builder.HasIndex(x => x.ProductId)
            .HasDatabaseName("IX_InventoryItems_ProductId");

        builder.HasIndex(x => x.IsOutOfStock)
            .HasDatabaseName("IX_InventoryItems_IsOutOfStock");

        builder.HasIndex(x => new { x.SellerId, x.IsOutOfStock })
            .HasDatabaseName("IX_InventoryItems_Seller_OutOfStock");

        // Relationships
        builder.HasMany(x => x.Reservations)
            .WithOne(x => x.InventoryItem)
            .HasForeignKey(x => x.InventoryItemId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(x => x.Movements)
            .WithOne(x => x.InventoryItem)
            .HasForeignKey(x => x.InventoryItemId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}