using InventoryService.Domain.Entities;
using InventoryService.Infrastructure.Data;
using InventoryService.Infrastructure.Outbox;
using System.Text.Json;

namespace InventoryService.Infrastructure.Kafka;

/// <summary>
/// Publishes inventory events to Kafka via Outbox pattern for transactional guarantees
/// </summary>
public class EventPublisher : IEventPublisher
{
    private readonly InventoryDbContext _context;

    public EventPublisher(InventoryDbContext context)
    {
        _context = context;
    }

    public async Task PublishInventoryReservedAsync(
        InventoryItem item,
        StockReservation reservation,
        string? correlationId,
        CancellationToken cancellationToken = default)
    {
        var evt = new KafkaEvent<ReservedPayload>
        {
            EventType = "inventory.reserved",
            AggregateType = "InventoryItem",
            AggregateId = item.Id.ToString(),
            Payload = new ReservedPayload
            {
                InventoryItemId = item.Id.ToString(),
                ReservationId = reservation.Id.ToString(),
                StockKey = item.GetStockKey(),
                Quantity = reservation.Quantity,
                AvailableQuantity = item.AvailableQuantity,
                ReservedQuantity = item.ReservedQuantity,
                ExpiresAt = reservation.ExpiresAt
            }
        };

        await AddOutboxMessageAsync(evt, cancellationToken);
    }

    public async Task PublishInventoryReleasedAsync(
        InventoryItem item,
        StockReservation reservation,
        string? correlationId,
        CancellationToken cancellationToken = default)
    {
        var evt = new KafkaEvent<ReleasedPayload>
        {
            EventType = "inventory.released",
            AggregateType = "InventoryItem",
            AggregateId = item.Id.ToString(),
            Payload = new ReleasedPayload
            {
                InventoryItemId = item.Id.ToString(),
                ReservationId = reservation.Id.ToString(),
                StockKey = item.GetStockKey(),
                Quantity = reservation.Quantity,
                AvailableQuantity = item.AvailableQuantity,
                ReservedQuantity = item.ReservedQuantity,
                Reason = reservation.ReleaseReason
            },
        };

        await AddOutboxMessageAsync(evt, cancellationToken);
    }

    public async Task PublishInventoryDecrementedAsync(
        InventoryItem item,
        int quantity,
        string? orderId,
        string? correlationId,
        CancellationToken cancellationToken = default)
    {
        var evt = new KafkaEvent<DecrementedPayload>
        {
            EventType = "inventory.decremented",
            AggregateType = "InventoryItem",
            AggregateId = item.Id.ToString(),
            Payload = new DecrementedPayload
            {
                InventoryItemId = item.Id.ToString(),
                StockKey = item.GetStockKey(),
                Quantity = quantity,
                OrderId = orderId,
                AvailableQuantity = item.AvailableQuantity,
                ReservedQuantity = item.ReservedQuantity
            },
        };

        await AddOutboxMessageAsync(evt, cancellationToken);
    }

    public async Task PublishInventoryUpdatedAsync(
        InventoryItem item,
        int previousQuantity,
        string? correlationId,
        CancellationToken cancellationToken = default)
    {
        var evt = new KafkaEvent<UpdatedPayload>
        {
            EventType = "inventory.updated",
            AggregateType = "InventoryItem",
            AggregateId = item.Id.ToString(),
            Payload = new UpdatedPayload
            {
                InventoryItemId = item.Id.ToString(),
                StockKey = item.GetStockKey(),
                PreviousQuantity = previousQuantity,
                CurrentQuantity = item.AvailableQuantity,
                Delta = item.AvailableQuantity - previousQuantity,
                Reason = "Manual update"
            },
        };

        await AddOutboxMessageAsync(evt, cancellationToken);
    }

    public async Task PublishInventoryRestockedAsync(InventoryItem item, int quantity, string? correlationId, CancellationToken cancellationToken = default)
    {
        var evt = new KafkaEvent<RestockedPayload>
        {
            EventType = "inventory.restocked",
            AggregateType = "InventoryItem",
            AggregateId = item.Id.ToString(),
            Payload = new RestockedPayload
            {
                InventoryItemId = item.Id.ToString(),
                StockKey = item.GetStockKey(),
                Quantity = quantity,
                AvailableQuantity = item.AvailableQuantity,
                Reason = "Restocking"
            },
        };

        await AddOutboxMessageAsync(evt, cancellationToken);
    }

    public async Task PublishLowStockAsync(
        InventoryItem item,
        string? correlationId,
        CancellationToken cancellationToken = default)
    {
        var evt = new KafkaEvent<LowStockPayload>
        {
            EventType = "inventory.low_stock",
            AggregateType = "InventoryItem",
            AggregateId = item.Id.ToString(),
            Payload = new LowStockPayload
            {
                InventoryItemId = item.Id.ToString(),
                StockKey = item.GetStockKey(),
                AvailableQuantity = item.AvailableQuantity,
                MinimumThreshold = item.MinimumThreshold,
                SellerId = item.SellerId,
                ProductId = item.ProductId
            },
        };

        await AddOutboxMessageAsync(evt, cancellationToken);
    }

    public async Task PublishOutOfStockAsync(
        InventoryItem item,
        string? correlationId,
        CancellationToken cancellationToken = default)
    {
        var evt = new KafkaEvent<OutOfStockPayload>
        {
            EventType = "inventory.out_of_stock",
            AggregateType = "InventoryItem",
            AggregateId = item.Id.ToString(),
            Payload = new OutOfStockPayload
            {
                InventoryItemId = item.Id.ToString(),
                StockKey = item.GetStockKey(),
                SellerId = item.SellerId,
                ProductId = item.ProductId
            },
        };

        await AddOutboxMessageAsync(evt, cancellationToken);
    }

    private async Task AddOutboxMessageAsync<TPayload>(KafkaEvent<TPayload> kafkaEvent, CancellationToken cancellationToken)
    {
        // Serialize the entire KafkaEvent (with wrapper + payload)
        var payloadJson = JsonSerializer.Serialize(kafkaEvent, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = false
        });

        var message = new OutboxMessage(
            kafkaEvent.EventType,
            kafkaEvent.AggregateId,
            kafkaEvent.AggregateType,
            payloadJson);

        await _context.OutboxMessages.AddAsync(message, cancellationToken);
    }
}