namespace InventoryService.Domain.Entities;

/// <summary>
/// Represents an audit trail entry for inventory changes
/// </summary>
public class InventoryMovement
{
    public Guid Id { get; private set; }
    public Guid InventoryItemId { get; private set; }

    public MovementType Type { get; private set; }
    public int Quantity { get; private set; }

    // Snapshot of quantities after movement
    public int AvailableQuantityAfter { get; private set; }
    public int ReservedQuantityAfter { get; private set; }

    // Reference
    public Guid? ReferenceId { get; private set; }
    public string? ReferenceType { get; private set; }

    // Context
    public string? Reason { get; private set; }
    public Guid? PerformedBy { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    // Navigation
    public InventoryItem InventoryItem { get; private set; } = null!;

    private InventoryMovement() { } // EF Core

    public InventoryMovement(
        Guid inventoryItemId,
        MovementType type,
        int quantity,
        string? reason = null,
        int availableQuantityAfter = 0,
        int reservedQuantityAfter = 0,
        Guid? referenceId = null,
        string? referenceType = null,
        Guid? performedBy = null)
    {
        Id = Guid.NewGuid();
        InventoryItemId = inventoryItemId;
        Type = type;
        Quantity = Math.Abs(quantity);
        Reason = reason;
        AvailableQuantityAfter = availableQuantityAfter;
        ReservedQuantityAfter = reservedQuantityAfter;
        ReferenceId = referenceId;
        ReferenceType = referenceType;
        PerformedBy = performedBy;
        CreatedAt = DateTimeOffset.UtcNow;
    }

    public int GetTotalQuantityAfter() => AvailableQuantityAfter + ReservedQuantityAfter;
}