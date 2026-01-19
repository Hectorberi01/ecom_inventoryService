using InventoryService.Domain.ValueObjects;

namespace InventoryService.Application.DTOs;

// Requests
public class ReserveStockRequest
{
    public StockKey StockKey { get; set; } = null!;
    public int Quantity { get; set; }
    public string? CartId { get; set; }
    public Guid? UserId { get; set; }
    public string? SessionId { get; set; }
    public string? Reason { get; set; }
    public string? IdempotencyKey { get; set; }
    public string? CorrelationId { get; set; }
}

public class AdjustStockRequest
{
    public StockKey StockKey { get; set; } = null!;
    public int Delta { get; set; }
    public string Reason { get; set; } = string.Empty;
}

public class RestockRequest
{
    public StockKey StockKey { get; set; } = null!;
    public int Quantity { get; set; }
    public string Reason { get; set; } = string.Empty;
}

public class CheckAvailabilityRequest
{
    public StockKey StockKey { get; set; } = null!;
    public int Quantity { get; set; }
}

// Responses
public class AvailabilityCheckResult
{
    public bool IsAvailable { get; set; }
    public int AvailableQuantity { get; set; }
    public int ReservedQuantity { get; set; }
    public string Message { get; set; } = string.Empty;
}

public class ReservationResult
{
    public bool Success { get; set; }
    public Guid? ReservationId { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
    public string Message { get; set; } = string.Empty;
}

public class InventoryItemDto
{
    public Guid Id { get; set; }
    public StockKey StockKey { get; set; } = null!;
    public int AvailableQuantity { get; set; }
    public int ReservedQuantity { get; set; }
    public int TotalQuantity { get; set; }
    public int MinimumThreshold { get; set; }
    public bool IsOutOfStock { get; set; }
    public bool IsLowStock { get; set; }
    public DateTimeOffset LastUpdatedAt { get; set; }
}

public class ReservationDto
{
    public Guid Id { get; set; }
    public StockKey StockKey { get; set; } = null!;
    public int Quantity { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public TimeSpan TimeUntilExpiration { get; set; }
}

public class CreateInventoryItemResponse
{
    public Guid InventoryItemId { get; set; }
    public StockKey StockKey { get; set; } = null!;
    public int AvailableQuantity { get; set; }
    public string Message { get; set; } = string.Empty;
}

public class CreateInventoryItemRequest
{
    public StockKey StockKey { get; set; } = null!;
    public int InitialQuantity { get; set; }
    public int? ReorderPoint { get; set; }
    public int? ReorderQuantity { get; set; }
}