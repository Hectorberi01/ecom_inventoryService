using System.Text.Json.Serialization;
using InventoryService.Domain.ValueObjects;

namespace InventoryService.Infrastructure.Kafka;

public sealed record KafkaEvent<TPayload>
{
    [JsonPropertyName("eventId")]
    public string EventId { get; init; } = Guid.NewGuid().ToString();
    [JsonPropertyName("eventType")]
    public string EventType { get; init; } = default!;
    [JsonPropertyName("aggregateId")]
    public string AggregateId { get; init; } = default!;
    [JsonPropertyName("aggregateType")]
    public string AggregateType { get; init; } = default!;
    [JsonPropertyName("version")]
    public int Version { get; init; } = 1;
    [JsonPropertyName("timestamp")]
    public DateTime Timestamp { get; init; } = DateTime.UtcNow;
    [JsonPropertyName("payload")]
    public TPayload Payload { get; init; } = default!;
}

/// <summary>
/// Event metadata for traceability
/// </summary>
public sealed record EventMetadata
{
    [JsonPropertyName("source")]
    public string Source { get; init; } = "inventory-service";

    [JsonPropertyName("environment")]
    public string Environment { get; init; } = "production";

    [JsonPropertyName("publishedAt")]
    public DateTime PublishedAt { get; init; } = DateTime.UtcNow;
}

// ============================================================================
// Event Payloads
// ============================================================================

/// <summary>
/// Payload for inventory.reserved event
/// </summary>
public sealed record ReservedPayload
{
    [JsonPropertyName("inventoryItemId")]
    public string InventoryItemId { get; init; } = default!;

    [JsonPropertyName("reservationId")]
    public string ReservationId { get; init; } = default!;

    [JsonPropertyName("stockKey")]
    public StockKey StockKey { get; init; } = default!;

    [JsonPropertyName("quantity")]
    public int Quantity { get; init; }

    [JsonPropertyName("availableQuantity")]
    public int AvailableQuantity { get; init; }

    [JsonPropertyName("reservedQuantity")]
    public int ReservedQuantity { get; init; }

    [JsonPropertyName("expiresAt")]
    public DateTimeOffset ExpiresAt { get; init; }
}

/// <summary>
/// Payload for inventory.released event
/// </summary>
public sealed record ReleasedPayload
{
    [JsonPropertyName("inventoryItemId")]
    public string InventoryItemId { get; init; } = default!;

    [JsonPropertyName("reservationId")]
    public string ReservationId { get; init; } = default!;

    [JsonPropertyName("stockKey")]
    public StockKey StockKey { get; init; } = default!;

    [JsonPropertyName("quantity")]
    public int Quantity { get; init; }

    [JsonPropertyName("availableQuantity")]
    public int AvailableQuantity { get; init; }

    [JsonPropertyName("reservedQuantity")]
    public int ReservedQuantity { get; init; }

    [JsonPropertyName("reason")]
    public string? Reason { get; init; }
}

/// <summary>
/// Payload for inventory.decremented event (sale confirmed)
/// </summary>
public sealed record DecrementedPayload
{
    [JsonPropertyName("inventoryItemId")]
    public string InventoryItemId { get; init; } = default!;

    [JsonPropertyName("stockKey")]
    public StockKey StockKey { get; init; } = default!;

    [JsonPropertyName("quantity")]
    public int Quantity { get; init; }

    [JsonPropertyName("orderId")]
    public string? OrderId { get; init; }

    [JsonPropertyName("availableQuantity")]
    public int AvailableQuantity { get; init; }

    [JsonPropertyName("reservedQuantity")]
    public int ReservedQuantity { get; init; }
}

/// <summary>
/// Payload for inventory.updated event (general update)
/// </summary>
public sealed record UpdatedPayload
{
    [JsonPropertyName("inventoryItemId")]
    public string InventoryItemId { get; init; } = default!;

    [JsonPropertyName("stockKey")]
    public StockKey StockKey { get; init; } = default!;

    [JsonPropertyName("previousQuantity")]
    public int PreviousQuantity { get; init; }

    [JsonPropertyName("currentQuantity")]
    public int CurrentQuantity { get; init; }

    [JsonPropertyName("delta")]
    public int Delta { get; init; }

    [JsonPropertyName("reason")]
    public string? Reason { get; init; }
}

/// <summary>
/// Payload for inventory.restocked event
/// </summary>
public sealed record RestockedPayload
{
    [JsonPropertyName("inventoryItemId")]
    public string InventoryItemId { get; init; } = default!;

    [JsonPropertyName("stockKey")]
    public StockKey StockKey { get; init; } = default!;

    [JsonPropertyName("quantity")]
    public int Quantity { get; init; }

    [JsonPropertyName("availableQuantity")]
    public int AvailableQuantity { get; init; }

    [JsonPropertyName("reason")]
    public string? Reason { get; init; }
}

/// <summary>
/// Payload for inventory.low_stock event
/// </summary>
public sealed record LowStockPayload
{
    [JsonPropertyName("inventoryItemId")]
    public string InventoryItemId { get; init; } = default!;

    [JsonPropertyName("stockKey")]
    public StockKey StockKey { get; init; } = default!;

    [JsonPropertyName("availableQuantity")]
    public int AvailableQuantity { get; init; }

    [JsonPropertyName("minimumThreshold")]
    public int MinimumThreshold { get; init; }

    [JsonPropertyName("sellerId")]
    public Guid SellerId { get; init; }

    [JsonPropertyName("productId")]
    public Guid ProductId { get; init; }
}

/// <summary>
/// Payload for inventory.out_of_stock event
/// </summary>
public sealed record OutOfStockPayload
{
    [JsonPropertyName("inventoryItemId")]
    public string InventoryItemId { get; init; } = default!;

    [JsonPropertyName("stockKey")]
    public StockKey StockKey { get; init; } = default!;

    [JsonPropertyName("sellerId")]
    public Guid SellerId { get; init; }

    [JsonPropertyName("productId")]
    public Guid ProductId { get; init; }
}