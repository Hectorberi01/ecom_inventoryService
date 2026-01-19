using InventoryService.Domain.Entities;
using Microsoft.AspNetCore.SignalR;

namespace InventoryService.Infrastructure.SignalR;

/// <summary>
/// Sends real-time inventory notifications to connected clients via SignalR
/// </summary>
public class InventoryNotifier : IInventoryNotifier
{
    private readonly IHubContext<InventoryHub> _hubContext;

    public InventoryNotifier(IHubContext<InventoryHub> hubContext)
    {
        _hubContext = hubContext;
    }

    public async Task NotifyStockUpdatedAsync(
        InventoryItem item,
        CancellationToken cancellationToken = default)
    {
        var notification = new
        {
            inventoryItemId = item.Id,
            productId = item.ProductId,
            availableQuantity = item.AvailableQuantity,
            reservedQuantity = item.ReservedQuantity,
            isOutOfStock = item.IsOutOfStock,
            timestamp = DateTimeOffset.UtcNow
        };

        await _hubContext.Clients
            .Groups($"seller:{item.SellerId}", $"product:{item.ProductId}")
            .SendAsync("StockUpdated", notification, cancellationToken);
    }

    public async Task NotifyLowStockAsync(
        InventoryItem item,
        CancellationToken cancellationToken = default)
    {
        var notification = new
        {
            inventoryItemId = item.Id,
            productId = item.ProductId,
            availableQuantity = item.AvailableQuantity,
            minimumThreshold = item.MinimumThreshold,
            timestamp = DateTimeOffset.UtcNow
        };

        await _hubContext.Clients
            .Group($"seller:{item.SellerId}")
            .SendAsync("LowStock", notification, cancellationToken);
    }

    public async Task NotifyOutOfStockAsync(
        InventoryItem item,
        CancellationToken cancellationToken = default)
    {
        var notification = new
        {
            inventoryItemId = item.Id,
            productId = item.ProductId,
            timestamp = DateTimeOffset.UtcNow
        };

        await _hubContext.Clients
            .Groups($"seller:{item.SellerId}", $"product:{item.ProductId}")
            .SendAsync("OutOfStock", notification, cancellationToken);
    }

    public async Task NotifyRestockedAsync(
        InventoryItem item,
        CancellationToken cancellationToken = default)
    {
        var notification = new
        {
            inventoryItemId = item.Id,
            productId = item.ProductId,
            availableQuantity = item.AvailableQuantity,
            timestamp = DateTimeOffset.UtcNow
        };

        await _hubContext.Clients
            .Groups($"seller:{item.SellerId}", $"product:{item.ProductId}")
            .SendAsync("Restocked", notification, cancellationToken);
    }
}