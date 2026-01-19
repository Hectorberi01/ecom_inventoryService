using InventoryService.Domain.ValueObjects;

namespace InventoryService.Domain.Entities;

/// <summary>
/// Represents a temporary stock reservation (cart/checkout)
/// </summary>
public class StockReservation
{
    public Guid Id { get; private set; }
    public Guid InventoryItemId { get; private set; }

    // Context
    public string? CartId { get; private set; }
    public Guid? UserId { get; private set; }
    public string? SessionId { get; private set; }

    // Quantity
    public int Quantity { get; private set; }

    // Status
    public ReservationStatus Status { get; private set; }

    // TTL
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset? ReleasedAt { get; private set; }
    public DateTimeOffset? CommittedAt { get; private set; }

    // Reason/Notes
    public string? Reason { get; private set; }
    public string? ReleaseReason { get; private set; }

    // Idempotency
    public string? IdempotencyKey { get; private set; }

    // Correlation
    public string? CorrelationId { get; private set; }

    // Navigation
    public InventoryItem InventoryItem { get; private set; } = null!;

    private StockReservation() { } // EF Core

    public StockReservation(
        Guid inventoryItemId,
        int quantity,
        int ttlMinutes,
        string? cartId = null,
        Guid? userId = null,
        string? sessionId = null,
        string? reason = null,
        string? idempotencyKey = null,
        string? correlationId = null)
    {
        if (quantity <= 0)
            throw new ArgumentException("Quantity must be positive", nameof(quantity));

        if (ttlMinutes <= 0)
            throw new ArgumentException("TTL must be positive", nameof(ttlMinutes));

        Id = Guid.NewGuid();
        InventoryItemId = inventoryItemId;
        Quantity = quantity;
        CartId = cartId;
        UserId = userId;
        SessionId = sessionId;
        Reason = reason;
        IdempotencyKey = idempotencyKey;
        CorrelationId = correlationId;

        Status = ReservationStatus.Active;
        CreatedAt = DateTimeOffset.UtcNow;
        ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(ttlMinutes);
    }

    public bool IsExpired() => DateTimeOffset.UtcNow > ExpiresAt && Status == ReservationStatus.Active;

    public bool IsActive() => Status == ReservationStatus.Active && !IsExpired();

    public void Release(string? reason = null)
    {
        if (Status != ReservationStatus.Active)
            throw new InvalidOperationException($"Cannot release reservation with status: {Status}");

        Status = ReservationStatus.Released;
        ReleasedAt = DateTimeOffset.UtcNow;
        ReleaseReason = reason ?? "Manual release";
    }

    public void MarkExpired()
    {
        if (Status != ReservationStatus.Active)
            throw new InvalidOperationException($"Cannot expire reservation with status: {Status}");

        Status = ReservationStatus.Expired;
        ReleasedAt = DateTimeOffset.UtcNow;
        ReleaseReason = "TTL expired";
    }

    public void Commit()
    {
        if (Status != ReservationStatus.Active)
            throw new InvalidOperationException($"Cannot commit reservation with status: {Status}");

        if (IsExpired())
            throw new InvalidOperationException("Cannot commit expired reservation");

        Status = ReservationStatus.Committed;
        CommittedAt = DateTimeOffset.UtcNow;
    }

    public void ExtendExpiration(int additionalMinutes)
    {
        if (Status != ReservationStatus.Active)
            throw new InvalidOperationException($"Cannot extend reservation with status: {Status}");

        if (additionalMinutes <= 0)
            throw new ArgumentException("Additional minutes must be positive", nameof(additionalMinutes));

        ExpiresAt = ExpiresAt.AddMinutes(additionalMinutes);
    }

    public TimeSpan GetTimeUntilExpiration()
    {
        var remaining = ExpiresAt - DateTimeOffset.UtcNow;
        return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
    }
}

public enum ReservationStatus
{
    Active,     // Currently active reservation
    Committed,  // Converted to sale (payment validated)
    Released,   // Manually released
    Expired     // TTL expired
}