using System.Security.Cryptography;
using System.Text;
using InventoryService.Domain.ValueObjects;

namespace InventoryService.Domain.Entities;

/// <summary>
/// Represents a stock item entry with strong consistency guarantees
/// </summary>
public class InventoryItem
{
    public Guid Id { get; private set; }

    // Stock Key Components
    public Guid SellerId { get; private set; }
    public Guid ProductId { get; private set; }
    public Guid? VariantId { get; private set; }

    // Quantities
    public int AvailableQuantity { get; private set; }
    public int ReservedQuantity { get; private set; }

    // Configuration
    public int MinimumThreshold { get; private set; }
    public int ReorderQuantity { get; private set; }


    // Status
    public bool IsOutOfStock { get; private set; }

    // Timestamps
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset LastUpdatedAt { get; private set; }

    // Concurrency Token for Optimistic Locking
    //public byte[] RowVersion { get; private set; } = Array.Empty<byte>();

    // Options stored as JSON
    public string OptionsJson { get; private set; } = "[]";
    
    public string StockKeyHash { get; set; } = string.Empty;

    // Navigation
    public ICollection<StockReservation> Reservations { get; private set; } = new List<StockReservation>();
    public ICollection<InventoryMovement> Movements { get; private set; } = new List<InventoryMovement>();

    private InventoryItem() { } // EF Core

    public InventoryItem(
        StockKey stockKey,
        int initialQuantity,
        int minimumThreshold = 5)
    {
        if (initialQuantity < 0)
            throw new ArgumentException("Initial quantity cannot be negative", nameof(initialQuantity));

        if (minimumThreshold < 0)
            throw new ArgumentException("Minimum threshold cannot be negative", nameof(minimumThreshold));

        Id = Guid.NewGuid();
        SellerId = stockKey.SellerId;
        ProductId = stockKey.ProductId;
        VariantId = stockKey.VariantId;
        OptionsJson = SerializeOptions(stockKey.Options);
        StockKeyHash = stockKey.ToHashKey();

        AvailableQuantity = initialQuantity;
        ReservedQuantity = 0;
        MinimumThreshold = minimumThreshold;
        IsOutOfStock = initialQuantity == 0;

        CreatedAt = DateTimeOffset.UtcNow;
        LastUpdatedAt = DateTimeOffset.UtcNow;
    }

    public StockKey GetStockKey()
    {
        var options = DeserializeOptions(OptionsJson);
        return new StockKey(SellerId, ProductId, VariantId, options);
    }

    /// <summary>
    /// Reserve stock for a pending order/cart
    /// </summary>
    public void Reserve(int quantity, string reason)
    {
        if (quantity <= 0)
            throw new ArgumentException("Quantity must be positive", nameof(quantity));

        if (AvailableQuantity < quantity)
            throw new InvalidOperationException(
                $"Insufficient stock. Available: {AvailableQuantity}, Requested: {quantity}");

        AvailableQuantity -= quantity;
        ReservedQuantity += quantity;
        IsOutOfStock = AvailableQuantity == 0;
        LastUpdatedAt = DateTimeOffset.UtcNow;

        //RecordMovement(MovementType.Reservation, quantity, reason);
    }

    /// <summary>
    /// Release a reservation (cart abandoned, payment failed, etc.)
    /// </summary>
    public void Release(int quantity, string reason)
    {
        if (quantity <= 0)
            throw new ArgumentException("Quantity must be positive", nameof(quantity));

        if (ReservedQuantity < quantity)
            throw new InvalidOperationException(
                $"Cannot release more than reserved. Reserved: {ReservedQuantity}, Requested: {quantity}");

        AvailableQuantity += quantity;
        ReservedQuantity -= quantity;
        IsOutOfStock = AvailableQuantity == 0;
        LastUpdatedAt = DateTimeOffset.UtcNow;
    }

    /// <summary>
    /// Commit a reservation to final sale (payment validated)
    /// </summary>
    public void CommitReservation(int quantity, string reason)
    {
        if (quantity <= 0)
            throw new ArgumentException("Quantity must be positive", nameof(quantity));

        if (ReservedQuantity < quantity)
            throw new InvalidOperationException(
                $"Cannot commit more than reserved. Reserved: {ReservedQuantity}, Requested: {quantity}");

        // Just decrement reserved - available was already decremented during reservation
        ReservedQuantity -= quantity;
        LastUpdatedAt = DateTimeOffset.UtcNow;

        RecordMovement(MovementType.Sale, quantity, reason);
    }

    /// <summary>
    /// Adjust stock manually (admin/seller action)
    /// </summary>
    public void Adjust(int delta, string reason)
    {
        var newQuantity = AvailableQuantity + delta;
        if (newQuantity < 0)
            throw new InvalidOperationException(
                $"Adjustment would result in negative stock. Current: {AvailableQuantity}, Delta: {delta}");

        AvailableQuantity = newQuantity;
        IsOutOfStock = AvailableQuantity == 0;
        LastUpdatedAt = DateTimeOffset.UtcNow;

        //RecordMovement(MovementType.Adjustment, Math.Abs(delta), reason);
    }
    
    public void Initialize(int quantity)
    {
        if (quantity < 0)
            throw new ArgumentException("Quantity cannot be negative", nameof(quantity));

        AvailableQuantity = quantity;
        IsOutOfStock = quantity == 0;
        LastUpdatedAt = DateTimeOffset.UtcNow;

        if (quantity > 0)
        {
            RecordMovement(MovementType.Restock, quantity, "Initial stock");
        }
    }
    
    /// <summary>
    /// Update reorder settings (threshold and quantity)
    /// </summary>
    public void UpdateReorderSettings(int reorderPoint, int reorderQuantity)
    {
        if (reorderPoint < 0)
            throw new ArgumentException("Reorder point cannot be negative", nameof(reorderPoint));

        if (reorderQuantity < 0)
            throw new ArgumentException("Reorder quantity cannot be negative", nameof(reorderQuantity));

        MinimumThreshold = reorderPoint;
        ReorderQuantity = reorderQuantity;
        LastUpdatedAt = DateTimeOffset.UtcNow;
    }


    /// <summary>
    /// Restock inventory
    /// </summary>
    public void Restock(int quantity, string reason)
    {
        if (quantity <= 0)
            throw new ArgumentException("Restock quantity must be positive", nameof(quantity));

        AvailableQuantity += quantity;
        IsOutOfStock = false;
        LastUpdatedAt = DateTimeOffset.UtcNow;
        Console.WriteLine($"Available quantity in Restock :{AvailableQuantity}");
        //RecordMovement(MovementType.Restock, quantity, reason);
    }

    /// <summary>
    /// Process a return (customer returned product)
    /// </summary>
    public void ProcessReturn(int quantity, string reason)
    {
        if (quantity <= 0)
            throw new ArgumentException("Return quantity must be positive", nameof(quantity));

        AvailableQuantity += quantity;
        IsOutOfStock = false;
        LastUpdatedAt = DateTimeOffset.UtcNow;

        //RecordMovement(MovementType.Return, quantity, reason);
    }

    public void UpdateMinimumThreshold(int newThreshold)
    {
        if (newThreshold < 0)
            throw new ArgumentException("Threshold cannot be negative", nameof(newThreshold));

        MinimumThreshold = newThreshold;
        LastUpdatedAt = DateTimeOffset.UtcNow;
    }

    public bool IsLowStock() => AvailableQuantity <= MinimumThreshold && AvailableQuantity > 0;

    public int GetTotalQuantity() => AvailableQuantity + ReservedQuantity;

    private void RecordMovement(MovementType type, int quantity, string reason)
    {
        var movement = new InventoryMovement(
            Id,
            type,
            quantity,
            reason,
            AvailableQuantity,
            ReservedQuantity);

        Movements.Add(movement);
    }

    private static string SerializeOptions(IReadOnlyList<OptionSelection> options)
    {
        if (!options.Any()) return "[]";
        return System.Text.Json.JsonSerializer.Serialize(options);
    }

    private static IReadOnlyList<OptionSelection> DeserializeOptions(string json)
    {
        if (string.IsNullOrWhiteSpace(json) || json == "[]")
            return Array.Empty<OptionSelection>();

        return System.Text.Json.JsonSerializer.Deserialize<List<OptionSelection>>(json)
               ?? new List<OptionSelection>();
    }
}

public enum MovementType
{
    Restock,        // Réapprovisionnement
    Sale,           // Vente (commit)
    Return,         // Retour client
    Adjustment,     // Ajustement manuel
    Reservation,    // Réservation
    Release,        // Libération réservation
    Damage,         // Perte/casse
    Transfer        // Transfert entre entrepôts
}