using InventoryService.Domain.ValueObjects;

namespace InventoryService.Application.Payload;

public class ReservedPayload
{
    public string InventoryItemId { get; set; }
    public string ReservationId { get; set; }
    public StockKey StockKey { get; set; }
    public int Quantity { get; set; }
    public int AvailableQuantity { get; set; }
    public int ReservedQuantity { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
}
