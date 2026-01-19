using Microsoft.AspNetCore.SignalR;

namespace InventoryService.Infrastructure.SignalR;

/// <summary>
/// SignalR Hub for real-time inventory updates.
/// Clients can subscribe to specific sellers or products to receive notifications.
/// </summary>
public class InventoryHub : Hub
{
    /// <summary>
    /// Subscribe to all inventory updates for a specific seller
    /// </summary>
    public async Task SubscribeToSeller(Guid sellerId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, $"seller:{sellerId}");
    }

    /// <summary>
    /// Unsubscribe from seller inventory updates
    /// </summary>
    public async Task UnsubscribeFromSeller(Guid sellerId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"seller:{sellerId}");
    }

    /// <summary>
    /// Subscribe to inventory updates for a specific product
    /// </summary>
    public async Task SubscribeToProduct(Guid productId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, $"product:{productId}");
    }

    /// <summary>
    /// Unsubscribe from product inventory updates
    /// </summary>
    public async Task UnsubscribeFromProduct(Guid productId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"product:{productId}");
    }

    public override async Task OnConnectedAsync()
    {
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        await base.OnDisconnectedAsync(exception);
    }
}