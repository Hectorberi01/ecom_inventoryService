using Confluent.Kafka;
using InventoryService.Application.Services;
using InventoryService.Domain.ValueObjects;
using InventoryService.Infrastructure.Data;
using InventoryService.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Text.Json;

namespace InventoryService.Infrastructure.Kafka;

/// <summary>
/// Background service that consumes events from other services (cart, order, payment)
/// and processes them idempotently
/// </summary>
public class EventConsumer : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<EventConsumer> _logger;
    private readonly KafkaSettings _kafkaSettings;
    private readonly string[] _topics;

    public EventConsumer(IServiceProvider serviceProvider, ILogger<EventConsumer> logger, KafkaSettings kafkaSettings)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
        _kafkaSettings = kafkaSettings;

        // Subscribe to events from other services
        _topics = new[]
        {
            "cart.events",
            "order.events",
            "payment.events"
        };
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Event Consumer starting. Subscribing to topics: {Topics}", string.Join(", ", _topics));

        var config = new ConsumerConfig
        {
            BootstrapServers = _kafkaSettings.BootstrapServers,
            GroupId = _kafkaSettings.GroupId,
            AutoOffsetReset = AutoOffsetReset.Earliest,
            EnableAutoCommit = false, // Manual commit for exactly-once semantics
            SessionTimeoutMs = _kafkaSettings.SessionTimeoutMs,
            MaxPollIntervalMs = _kafkaSettings.MaxPollIntervalMs
        };

        using var consumer = new ConsumerBuilder<string, string>(config)
            .SetErrorHandler((_, e) =>
            {
                _logger.LogError("Kafka consumer error: {Reason}", e.Reason);
            })
            .Build();

        consumer.Subscribe(_topics);

        _logger.LogInformation("Event Consumer started successfully");

        try
        {
            await Task.Yield();
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    var consumeResult = consumer.Consume(TimeSpan.FromSeconds(1));

                    if (consumeResult != null)
                    {
                        await ProcessEventAsync(consumeResult.Message.Value, consumeResult.Topic, stoppingToken);

                        // Commit offset after successful processing
                        consumer.Commit(consumeResult);

                        _logger.LogDebug("Committed offset {Offset} for topic {Topic}", consumeResult.Offset, consumeResult.Topic);
                    }
                }
                catch (ConsumeException ex)
                {
                    _logger.LogError(ex, "Error consuming message from Kafka");
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Unexpected error processing event");
                }
            }
        }
        finally
        {
            consumer.Close();
            _logger.LogInformation("Event Consumer stopped");
        }
    }

    private async Task ProcessEventAsync(string messageValue, string topic, CancellationToken cancellationToken)
    {
        KafkaEvent? kafkaEvent = null;

        try
        {
            kafkaEvent = JsonSerializer.Deserialize<KafkaEvent>(messageValue);

            if (kafkaEvent == null)
            {
                _logger.LogWarning("Received null event from topic {Topic}", topic);
                return;
            }

            if (string.IsNullOrEmpty(kafkaEvent.EventId) || string.IsNullOrEmpty(kafkaEvent.EventType))
            {
                _logger.LogWarning("Received invalid event without EventId or EventType from topic {Topic}", topic);
                return;
            }

            _logger.LogInformation("Processing event {EventType} ({EventId}) from topic {Topic}", kafkaEvent.EventType, kafkaEvent.EventId, topic);

            using var scope = _serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();

            // Idempotency check - have we already processed this event?
            var alreadyProcessed = await context.ProcessedEvents
                .AnyAsync(e => e.EventId == kafkaEvent.EventId, cancellationToken);

            if (alreadyProcessed)
            {
                _logger.LogDebug("Event {EventId} already processed, skipping", kafkaEvent.EventId);
                return;
            }

            // Process based on event type
            await ProcessEventByTypeAsync(kafkaEvent, scope, cancellationToken);

            // Mark as processed
            var processedEvent = new ProcessedEvent(kafkaEvent.EventId, kafkaEvent.EventType, kafkaEvent.CorrelationId);

            await context.ProcessedEvents.AddAsync(processedEvent, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Successfully processed event {EventType} ({EventId})", kafkaEvent.EventType, kafkaEvent.EventId);
        }
        catch (JsonException ex)
        {
            _logger.LogError(ex, "Failed to deserialize event from topic {Topic}", topic);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to process event {EventType} ({EventId}) from topic {Topic}",
                kafkaEvent?.EventType ?? "unknown",
                kafkaEvent?.EventId ?? "unknown",
                topic);
            throw; // Re-throw to prevent commit
        }
    }

    private async Task ProcessEventByTypeAsync(KafkaEvent kafkaEvent, IServiceScope scope, CancellationToken cancellationToken)
    {
        var inventoryService = scope.ServiceProvider.GetRequiredService<IInventoryService>();

        switch (kafkaEvent.EventType)
        {
            case "cart.item_added":
                await HandleCartItemAdded(kafkaEvent, inventoryService, cancellationToken);
                break;

            case "cart.item_removed":
                await HandleCartItemRemoved(kafkaEvent, inventoryService, cancellationToken);
                break;

            case "cart.checked_out":
                await HandleCartCheckedOut(kafkaEvent, inventoryService, cancellationToken);
                break;

            case "payment.failed":
                await HandlePaymentFailed(kafkaEvent, inventoryService, cancellationToken);
                break;

            case "payment.succeeded":
                await HandlePaymentSucceeded(kafkaEvent, inventoryService, cancellationToken);
                break;

            case "order.cancelled":
                await HandleOrderCancelled(kafkaEvent, inventoryService, cancellationToken);
                break;

            case "return.received":
                await HandleReturnReceived(kafkaEvent, inventoryService, cancellationToken);
                break;

            default:
                _logger.LogDebug("Unhandled event type: {EventType}", kafkaEvent.EventType);
                break;
        }
    }

    private async Task HandleCartItemAdded(KafkaEvent kafkaEvent, IInventoryService inventoryService, CancellationToken cancellationToken)
    {
        // Optional: Check availability when item is added to cart
        // This is informational only - actual reservation happens at checkout
        _logger.LogDebug("Cart item added: {EventId}", kafkaEvent.EventId);
    }

    private async Task HandleCartItemRemoved(KafkaEvent kafkaEvent, IInventoryService inventoryService, CancellationToken cancellationToken)
    {
        // Optional: If we had pre-reserved, release here
        _logger.LogDebug("Cart item removed: {EventId}", kafkaEvent.EventId);
    }

    private async Task HandleCartCheckedOut(KafkaEvent kafkaEvent, IInventoryService inventoryService, CancellationToken cancellationToken)
    {
        var payload = JsonSerializer.Deserialize<CartCheckedOutPayload>(kafkaEvent.Payload.ToString() ?? "{}");

        if (payload?.Items == null || !payload.Items.Any())
        {
            _logger.LogWarning("Cart checked out event has no items");
            return;
        }

        _logger.LogInformation("Processing cart checkout with {Count} items, CartId: {CartId}", payload.Items.Count, payload.CartId);

        // Reserve stock for each item in the cart
        foreach (var item in payload.Items)
        {
            try
            {
                var stockKey = CreateStockKey(item);

                var request = new Application.DTOs.ReserveStockRequest
                {
                    StockKey = stockKey,
                    Quantity = item.Quantity,
                    CartId = payload.CartId,
                    UserId = payload.UserId,
                    Reason = "Cart checkout",
                    IdempotencyKey = $"{kafkaEvent.EventId}-{item.ProductId}",
                    CorrelationId = kafkaEvent.CorrelationId
                };

                var result = await inventoryService.ReserveStockAsync(request, cancellationToken);

                if (!result.Success)
                {
                    _logger.LogWarning(
                        "Failed to reserve stock for product {ProductId}: {Message}",
                        item.ProductId,
                        result.Message);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Error reserving stock for product {ProductId}",
                    item.ProductId);
            }
        }
    }

    private async Task HandlePaymentFailed(
        KafkaEvent kafkaEvent,
        IInventoryService inventoryService,
        CancellationToken cancellationToken)
    {
        var payload = JsonSerializer.Deserialize<PaymentPayload>(
            kafkaEvent.Payload.ToString() ?? "{}");

        if (payload?.ReservationIds == null || !payload.ReservationIds.Any())
        {
            _logger.LogWarning("Payment failed event has no reservation IDs");
            return;
        }

        _logger.LogInformation(
            "Releasing {Count} reservations due to payment failure",
            payload.ReservationIds.Count);

        // Release all reservations
        foreach (var reservationId in payload.ReservationIds)
        {
            try
            {
                await inventoryService.ReleaseReservationAsync(
                    reservationId,
                    "Payment failed",
                    cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Error releasing reservation {ReservationId}",
                    reservationId);
            }
        }
    }

    private async Task HandlePaymentSucceeded(
        KafkaEvent kafkaEvent,
        IInventoryService inventoryService,
        CancellationToken cancellationToken)
    {
        var payload = JsonSerializer.Deserialize<PaymentPayload>(
            kafkaEvent.Payload.ToString() ?? "{}");

        if (payload?.ReservationIds == null || !payload.ReservationIds.Any())
        {
            _logger.LogWarning("Payment succeeded event has no reservation IDs");
            return;
        }

        _logger.LogInformation(
            "Committing {Count} reservations due to payment success, OrderId: {OrderId}",
            payload.ReservationIds.Count,
            payload.OrderId);

        // Commit all reservations (convert to final sales)
        foreach (var reservationId in payload.ReservationIds)
        {
            try
            {
                await inventoryService.CommitReservationAsync(
                    reservationId,
                    payload.OrderId,
                    cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Error committing reservation {ReservationId}",
                    reservationId);
            }
        }
    }

    private async Task HandleOrderCancelled(
        KafkaEvent kafkaEvent,
        IInventoryService inventoryService,
        CancellationToken cancellationToken)
    {
        var payload = JsonSerializer.Deserialize<OrderPayload>(
            kafkaEvent.Payload.ToString() ?? "{}");

        if (payload?.ReservationIds == null || !payload.ReservationIds.Any())
        {
            _logger.LogWarning("Order cancelled event has no reservation IDs");
            return;
        }

        _logger.LogInformation(
            "Releasing {Count} reservations due to order cancellation, OrderId: {OrderId}",
            payload.ReservationIds.Count,
            payload.OrderId);

        // Release all reservations
        foreach (var reservationId in payload.ReservationIds)
        {
            try
            {
                await inventoryService.ReleaseReservationAsync(
                    reservationId,
                    $"Order {payload.OrderId} cancelled",
                    cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Error releasing reservation {ReservationId} for cancelled order",
                    reservationId);
            }
        }
    }

    private async Task HandleReturnReceived(
        KafkaEvent kafkaEvent,
        IInventoryService inventoryService,
        CancellationToken cancellationToken)
    {
        var payload = JsonSerializer.Deserialize<ReturnPayload>(
            kafkaEvent.Payload.ToString() ?? "{}");

        if (payload?.Items == null || !payload.Items.Any())
        {
            _logger.LogWarning("Return received event has no items");
            return;
        }

        _logger.LogInformation(
            "Processing return with {Count} items, ReturnId: {ReturnId}",
            payload.Items.Count,
            payload.ReturnId);

        // Restock returned items
        foreach (var item in payload.Items)
        {
            try
            {
                var stockKey = CreateStockKey(item);

                await inventoryService.RestockAsync(
                    stockKey,
                    item.Quantity,
                    $"Return {payload.ReturnId}",
                    cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Error restocking returned product {ProductId}",
                    item.ProductId);
            }
        }
    }

    private StockKey CreateStockKey(CartItemPayload item)
    {
        var options = item.Options?.Select(o => new OptionSelection(
            o.OptionId,
            o.OptionCode,
            o.OptionValueId,
            o.OptionValue)).ToList();

        return new StockKey(
            item.SellerId,
            item.ProductId,
            item.VariantId,
            options);
    }
}

// ============================================================================
// Event Models
// ============================================================================

public class KafkaEvent
{
    public string EventId { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty;
    public string AggregateId { get; set; } = string.Empty;
    public string AggregateType { get; set; } = string.Empty;
    public int Version { get; set; }
    public DateTime Timestamp { get; set; }
    public string? CorrelationId { get; set; }
    public string? CausationId { get; set; }
    public string? UserId { get; set; }
    public JsonElement Payload { get; set; }
    public JsonElement? Metadata { get; set; }
}

public class CartCheckedOutPayload
{
    public string CartId { get; set; } = string.Empty;
    public Guid? UserId { get; set; }
    public List<CartItemPayload> Items { get; set; } = new();
}

public class CartItemPayload
{
    public Guid SellerId { get; set; }
    public Guid ProductId { get; set; }
    public Guid? VariantId { get; set; }
    public int Quantity { get; set; }
    public List<OptionPayload>? Options { get; set; }
}

public class OptionPayload
{
    public Guid OptionId { get; set; }
    public string? OptionCode { get; set; }
    public Guid? OptionValueId { get; set; }
    public string? OptionValue { get; set; }
}

public class PaymentPayload
{
    public string? OrderId { get; set; }
    public List<Guid> ReservationIds { get; set; } = new();
}

public class OrderPayload
{
    public string OrderId { get; set; } = string.Empty;
    public List<Guid> ReservationIds { get; set; } = new();
}

public class ReturnPayload
{
    public string ReturnId { get; set; } = string.Empty;
    public List<CartItemPayload> Items { get; set; } = new();
}