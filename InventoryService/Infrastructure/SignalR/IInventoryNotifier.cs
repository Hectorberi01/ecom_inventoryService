using InventoryService.Domain.Entities;

namespace InventoryService.Infrastructure.SignalR;

/// <summary>
/// Interface for sending real-time inventory notifications via SignalR
/// </summary>
public interface IInventoryNotifier
{
    Task NotifyStockUpdatedAsync(
        InventoryItem item, 
        CancellationToken cancellationToken = default);

    Task NotifyLowStockAsync(
        InventoryItem item, 
        CancellationToken cancellationToken = default);

    Task NotifyOutOfStockAsync(
        InventoryItem item, 
        CancellationToken cancellationToken = default);

    Task NotifyRestockedAsync(
        InventoryItem item, 
        CancellationToken cancellationToken = default);
}