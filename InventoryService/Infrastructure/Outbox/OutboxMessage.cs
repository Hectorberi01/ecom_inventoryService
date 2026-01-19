namespace InventoryService.Infrastructure.Outbox;

/// <summary>
/// Outbox pattern: Ensures events are published transactionally with database changes
/// </summary>
public class OutboxMessage
{
    public Guid Id { get; set; }
    public string EventType { get; set; } = string.Empty;
    public string AggregateId { get; set; } = string.Empty;
    public string AggregateType { get; set; } = string.Empty;
    public string Payload { get; set; } = string.Empty;
    public string? CorrelationId { get; set; }
    public string? CausationId { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    public DateTimeOffset? ProcessedAt { get; set; }
    public string? Error { get; set; }
    public int RetryCount { get; set; }
    public DateTimeOffset? NextRetryAt { get; set; }

    public OutboxMessage() { }

    public OutboxMessage(
        string eventType,
        string aggregateId,
        string aggregateType,
        string payload,
        string? correlationId = null,
        string? causationId = null)
    {
        Id = Guid.NewGuid();
        EventType = eventType;
        AggregateId = aggregateId;
        AggregateType = aggregateType;
        Payload = payload;
        CorrelationId = correlationId;
        CausationId = causationId;
        OccurredAt = DateTimeOffset.UtcNow;
        RetryCount = 0;
    }

    public bool IsProcessed() => ProcessedAt.HasValue;

    public void MarkAsProcessed()
    {
        ProcessedAt = DateTimeOffset.UtcNow;
        Error = null;
    }

    public void RecordError(string error)
    {
        Error = error;
        RetryCount++;
        
        // Exponential backoff: 1min, 5min, 15min, 1h, 6h
        var delayMinutes = RetryCount switch
        {
            1 => 1,
            2 => 5,
            3 => 15,
            4 => 60,
            _ => 360
        };

        NextRetryAt = DateTimeOffset.UtcNow.AddMinutes(delayMinutes);
    }

    public bool ShouldRetry() => RetryCount < 10 && !IsProcessed();

    public bool IsReadyForRetry() =>
        ShouldRetry() && (!NextRetryAt.HasValue || DateTimeOffset.UtcNow >= NextRetryAt.Value);
}