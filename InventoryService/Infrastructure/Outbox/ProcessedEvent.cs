namespace InventoryService.Infrastructure.Outbox;

/// <summary>
/// Inbox pattern: Tracks processed events for idempotent consumption
/// </summary>
public class ProcessedEvent
{
    public string EventId { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty;
    public DateTimeOffset ProcessedAt { get; set; }
    public string? CorrelationId { get; set; }

    public ProcessedEvent() { }

    public ProcessedEvent(string eventId, string eventType, string? correlationId = null)
    {
        EventId = eventId;
        EventType = eventType;
        CorrelationId = correlationId;
        ProcessedAt = DateTimeOffset.UtcNow;
    }
}