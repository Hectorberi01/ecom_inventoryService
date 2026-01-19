using InventoryService.Domain.Entities;

namespace InventoryService.Infrastructure.Kafka;

/// <summary>
/// Interface for publishing inventory events to Kafka via Outbox pattern
/// </summary>
public interface IEventPublisher
{
    Task PublishInventoryReservedAsync(
        InventoryItem item, 
        StockReservation reservation, 
        string? correlationId, 
        CancellationToken cancellationToken = default);

    Task PublishInventoryReleasedAsync(
        InventoryItem item, 
        StockReservation reservation, 
        string? correlationId, 
        CancellationToken cancellationToken = default);

    Task PublishInventoryDecrementedAsync(
        InventoryItem item, 
        int quantity, 
        string? orderId, 
        string? correlationId, 
        CancellationToken cancellationToken = default);

    Task PublishInventoryUpdatedAsync(
        InventoryItem item, 
        int previousQuantity, 
        string? correlationId, 
        CancellationToken cancellationToken = default);

    Task PublishInventoryRestockedAsync(
        InventoryItem item, 
        int quantity, 
        string? correlationId, 
        CancellationToken cancellationToken = default);

    Task PublishLowStockAsync(
        InventoryItem item, 
        string? correlationId, 
        CancellationToken cancellationToken = default);

    Task PublishOutOfStockAsync(
        InventoryItem item, 
        string? correlationId, 
        CancellationToken cancellationToken = default);
}