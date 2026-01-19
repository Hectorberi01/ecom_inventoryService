namespace InventoryService.Infrastructure.Kafka;

/// <summary>
/// Configuration settings for Apache Kafka integration
/// </summary>
public class KafkaSettings
{
    /// <summary>
    /// Kafka bootstrap servers (comma-separated list)
    /// Example: "localhost:9092" or "broker1:9092,broker2:9092"
    /// </summary>
    public string BootstrapServers { get; set; } = "localhost:9092";

    /// <summary>
    /// Consumer group ID for this service instance
    /// </summary>
    public string GroupId { get; set; } = "inventory-service-group";

    /// <summary>
    /// Topic name for publishing inventory events
    /// </summary>
    public string InventoryTopic { get; set; } = "inventory.events";

    /// <summary>
    /// Whether to auto-commit offsets (default: false for manual control)
    /// </summary>
    public bool EnableAutoCommit { get; set; } = false;

    /// <summary>
    /// Auto offset reset policy (Earliest or Latest)
    /// </summary>
    public string AutoOffsetReset { get; set; } = "Earliest";

    /// <summary>
    /// Session timeout in milliseconds
    /// </summary>
    public int SessionTimeoutMs { get; set; } = 10000;

    /// <summary>
    /// Maximum poll interval in milliseconds
    /// </summary>
    public int MaxPollIntervalMs { get; set; } = 300000;

    /// <summary>
    /// Enable idempotence for producer (recommended for exactly-once semantics)
    /// </summary>
    public bool EnableIdempotence { get; set; } = true;

    /// <summary>
    /// Message timeout in milliseconds
    /// </summary>
    public int MessageTimeoutMs { get; set; } = 30000;
}