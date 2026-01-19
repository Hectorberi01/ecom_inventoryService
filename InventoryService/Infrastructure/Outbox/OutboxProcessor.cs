
using Confluent.Kafka;
using InventoryService.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using InventoryService.Infrastructure.Kafka;

namespace InventoryService.Infrastructure.Outbox;

/// <summary>
/// Background service that processes outbox messages and publishes them to Kafka
/// Implements the Outbox Pattern for reliable event publishing
/// </summary>
public class OutboxProcessor : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<OutboxProcessor> _logger;
    private readonly KafkaSettings _kafkaSettings;
    private readonly TimeSpan _processingInterval = TimeSpan.FromSeconds(5);

    public OutboxProcessor(
        IServiceProvider serviceProvider,
        ILogger<OutboxProcessor> logger,
        KafkaSettings kafkaSettings)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
        _kafkaSettings = kafkaSettings;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Outbox Processor starting");

        // Wait a bit on startup to allow the database to be ready
        await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessOutboxMessagesAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing outbox messages");
            }

            await Task.Delay(_processingInterval, stoppingToken);
        }

        _logger.LogInformation("Outbox Processor stopped");
    }

    private async Task ProcessOutboxMessagesAsync(CancellationToken cancellationToken)
    {
        using var scope = _serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();

        // Get unprocessed or ready-to-retry messages
        var messages = await context.OutboxMessages
            .Where(m => m.ProcessedAt == null &&
                       (m.NextRetryAt == null || m.NextRetryAt <= DateTimeOffset.UtcNow))
            .OrderBy(m => m.OccurredAt)
            .Take(100) // Process in batches
            .ToListAsync(cancellationToken);

        if (!messages.Any())
        {
            _logger.LogDebug("No outbox messages to process");
            return;
        }

        _logger.LogInformation("Processing {Count} outbox messages", messages.Count);

        var producerConfig = new ProducerConfig
        {
            BootstrapServers = _kafkaSettings.BootstrapServers,
            EnableIdempotence = _kafkaSettings.EnableIdempotence,
            MessageTimeoutMs = _kafkaSettings.MessageTimeoutMs,
            Acks = Acks.All, // Wait for all replicas to acknowledge
            MaxInFlight = 5,
            EnableDeliveryReports = true
        };

        using var producer = new ProducerBuilder<string, string>(producerConfig)
            .SetErrorHandler((_, e) =>
            {
                _logger.LogError("Kafka producer error: {Reason}", e.Reason);
            })
            .Build();

        foreach (var message in messages)
        {
            try
            {
                var kafkaMessage = BuildKafkaMessage(message);
                var kafkaMessageJson = JsonSerializer.Serialize(kafkaMessage, new JsonSerializerOptions
                {
                    PropertyNamingPolicy = JsonNamingPolicy.CamelCase
                });

                var deliveryResult = await producer.ProduceAsync(
                    _kafkaSettings.InventoryTopic,
                    new Message<string, string>
                    {
                        Key = message.AggregateId,
                        Value = kafkaMessageJson,
                        Headers = new Headers
                        {
                            { "eventId", System.Text.Encoding.UTF8.GetBytes(message.Id.ToString()) },
                            { "eventType", System.Text.Encoding.UTF8.GetBytes(message.EventType) },
                            { "correlationId", System.Text.Encoding.UTF8.GetBytes(message.CorrelationId ?? "") }
                        }
                    },
                    cancellationToken);

                // Mark as processed
                message.MarkAsProcessed();

                _logger.LogInformation(
                    "Published event {EventType} for {AggregateId} to partition {Partition} offset {Offset}",
                    message.EventType,
                    message.AggregateId,
                    deliveryResult.Partition.Value,
                    deliveryResult.Offset.Value);
            }
            catch (ProduceException<string, string> ex)
            {
                _logger.LogError(
                    ex,
                    "Failed to publish event {EventType} for {AggregateId} to Kafka",
                    message.EventType,
                    message.AggregateId);

                message.RecordError(ex.Error.Reason);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Unexpected error publishing event {EventType} for {AggregateId}",
                    message.EventType,
                    message.AggregateId);

                message.RecordError(ex.Message);
            }
        }

        // Save all changes (processed + error states)
        await context.SaveChangesAsync(cancellationToken);

        var successCount = messages.Count(m => m.IsProcessed());
        var errorCount = messages.Count(m => !m.IsProcessed());

        _logger.LogInformation(
            "Outbox processing completed. Success: {SuccessCount}, Errors: {ErrorCount}",
            successCount,
            errorCount);
    }

    private static object BuildKafkaMessage(OutboxMessage message)
    {
        object? payload;

        try
        {
            payload = JsonSerializer.Deserialize<object>(message.Payload);
        }
        catch (JsonException)
        {
            // If deserialization fails, use the raw payload
            payload = message.Payload;
        }

        if (payload == null) throw new Exception("Failed to deserialize payload");

        return payload;
    }
} 

/*eventId = Guid.NewGuid().ToString(), // Generate new event ID for Kafka
             eventType = message.EventType,
             aggregateId = message.AggregateId,
             aggregateType = message.AggregateType,
             version = 1,
             timestamp = message.OccurredAt,
             correlationId = message.CorrelationId,
             causationId = message.CausationId,*/ 
/*metadata = new
                                                             {
                                                                 source = "inventory-service",
                                                                 environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Production",
                                                                 publishedAt = DateTimeOffset.UtcNow,
                                                                 outboxMessageId = message.Id
                                                             }*/