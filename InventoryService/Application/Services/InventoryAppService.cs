using InventoryService.Application.DTOs;
using InventoryService.Domain.Entities;
using InventoryService.Domain.ValueObjects;
using InventoryService.Infrastructure.Data;
using InventoryService.Infrastructure.Kafka;
using InventoryService.Infrastructure.Redis;
using InventoryService.Infrastructure.Repositories;
using InventoryService.Infrastructure.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace InventoryService.Application.Services;

public interface IInventoryService
{
    Task<InventoryItem> CreateInventoryItemAsync(StockKey stockKey, int initialQuantity, int? reorderPoint = null,
        int? reorderQuantity = null, CancellationToken cancellationToken = default);

    Task<AvailabilityCheckResult> CheckAvailabilityAsync(StockKey stockKey, int quantity,
        CancellationToken cancellationToken = default);

    Task<ReservationResult> ReserveStockAsync(ReserveStockRequest request,
        CancellationToken cancellationToken = default);

    Task ReleaseReservationAsync(Guid reservationId, string? reason = null,
        CancellationToken cancellationToken = default);

    Task CommitReservationAsync(Guid reservationId, string? orderId = null,
        CancellationToken cancellationToken = default);

    Task AdjustStockAsync(StockKey stockKey, int delta, string reason, Guid? performedBy = null,
        CancellationToken cancellationToken = default);

    Task RestockAsync(StockKey stockKey, int quantity, string reason, CancellationToken cancellationToken = default);
    Task<InventoryItemDto?> GetInventoryAsync(StockKey stockKey, CancellationToken cancellationToken = default);
    Task<List<InventoryItemDto>> GetSellerInventoryAsync(Guid sellerId, CancellationToken cancellationToken = default);
}

public class InventoryAppService : IInventoryService
{
    private readonly InventoryDbContext _context;
    private readonly IInventoryRepository _inventoryRepository;
    private readonly IReservationRepository _reservationRepository;
    private readonly IReservationStore _reservationStore;
    private readonly IEventPublisher _eventPublisher;
    private readonly IInventoryNotifier _inventoryNotifier;
    private readonly ILogger<InventoryAppService> _logger;
    private readonly InventorySettings _settings;

    public InventoryAppService(
        InventoryDbContext context,
        IInventoryRepository inventoryRepository,
        IReservationRepository reservationRepository,
        IReservationStore reservationStore,
        IEventPublisher eventPublisher,
        IInventoryNotifier inventoryNotifier,
        ILogger<InventoryAppService> logger,
        InventorySettings settings)
    {
        _context = context;
        _inventoryRepository = inventoryRepository;
        _reservationRepository = reservationRepository;
        _reservationStore = reservationStore;
        _eventPublisher = eventPublisher;
        _inventoryNotifier = inventoryNotifier;
        _logger = logger;
        _settings = settings;
    }

    public async Task<InventoryItem> CreateInventoryItemAsync(
        StockKey stockKey,
        int initialQuantity,
        int? reorderPoint = null,
        int? reorderQuantity = null,
        CancellationToken cancellationToken = default)
    {
        if (initialQuantity < 0)
        {
            throw new ArgumentException("Initial quantity cannot be negative", nameof(initialQuantity));
        }

        if (reorderPoint.HasValue && reorderPoint.Value < 0)
        {
            throw new ArgumentException("Reorder point cannot be negative", nameof(reorderPoint));
        }

        if (reorderQuantity.HasValue && reorderQuantity.Value <= 0)
        {
            throw new ArgumentException("Reorder quantity must be positive", nameof(reorderQuantity));
        }

        _logger.LogInformation(
            "Creating inventory item for {StockKey} with initial quantity {Quantity}", stockKey.ToHashKey(),
            initialQuantity);

        // Check if item already exists
        var existing = await _inventoryRepository.GetByStockKeyAsync(stockKey, cancellationToken);
        if (existing != null)
        {
            throw new InvalidOperationException(
                $"Inventory item already exists for stock key {stockKey.ToHashKey()}");
        }

        // Create new inventory item
        var item = new InventoryItem(stockKey, initialQuantity);

        item.Initialize(initialQuantity);

        if (reorderPoint.HasValue)
        {
            item.UpdateReorderSettings(reorderPoint.Value, reorderQuantity ?? 0);
        }

        await _inventoryRepository.AddAsync(item, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);

        // Publish event
        await _eventPublisher.PublishInventoryUpdatedAsync(item, item.AvailableQuantity, correlationId: null,
            cancellationToken);

        // Notify via SignalR
        await _inventoryNotifier.NotifyStockUpdatedAsync(item, cancellationToken);

        _logger.LogInformation(
            "Created inventory item {InventoryItemId} for {StockKey} with {Quantity} units",
            item.Id,
            stockKey.ToHashKey(),
            initialQuantity);

        return item;
    }

    public async Task<AvailabilityCheckResult> CheckAvailabilityAsync(
        StockKey stockKey,
        int quantity,
        CancellationToken cancellationToken = default)
    {
        var item = await _inventoryRepository.GetByStockKeyAsync(stockKey, cancellationToken);

        if (item == null)
        {
            return new AvailabilityCheckResult
            {
                IsAvailable = false,
                AvailableQuantity = 0,
                Message = "Product not found in inventory"
            };
        }

        var isAvailable = item.AvailableQuantity >= quantity;

        return new AvailabilityCheckResult
        {
            IsAvailable = isAvailable,
            AvailableQuantity = item.AvailableQuantity,
            ReservedQuantity = item.ReservedQuantity,
            Message = isAvailable ? "Stock available" : "Insufficient stock"
        };
    }

    public async Task<ReservationResult> ReserveStockAsync(ReserveStockRequest request,
        CancellationToken cancellationToken = default)
    {
        // Idempotency check
        if (!string.IsNullOrEmpty(request.IdempotencyKey))
        {
            var existing = await _reservationRepository.GetByIdempotencyKeyAsync(
                request.IdempotencyKey,
                cancellationToken);

            if (existing != null)
            {
                _logger.LogInformation("Reservation already exists for idempotency key {Key}", request.IdempotencyKey);

                return new ReservationResult
                {
                    Success = true,
                    ReservationId = existing.Id,
                    ExpiresAt = existing.ExpiresAt,
                    Message = "Reservation already exists"
                };
            }
        }

        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var item = await _inventoryRepository.GetByStockKeyAsync(request.StockKey, cancellationToken);

            if (item == null)
            {
                return new ReservationResult
                {
                    Success = false,
                    Message = "Product not found in inventory"
                };
            }

            if (item.AvailableQuantity < request.Quantity)
            {
                return new ReservationResult
                {
                    Success = false,
                    Message = $"Insufficient stock. Available: {item.AvailableQuantity}, Requested: {request.Quantity}"
                };
            }

            // Reserve in database
            item.Reserve(request.Quantity, request.Reason ?? "Cart reservation");
            //RecordMovement(MovementType.Reservation, quantity, reason);
            
            var reservation = new StockReservation(
                item.Id,
                request.Quantity,
                _settings.ReservationTtlMinutes,
                request.CartId,
                request.UserId,
                request.SessionId,
                request.Reason,
                request.IdempotencyKey,
                request.CorrelationId);
            try
            {
                _context.InventoryItems.Update(item);
                var movement = new InventoryMovement(
                    item.Id,
                    MovementType.Reservation,
                    request.Quantity,
                    request.Reason,
                    item.AvailableQuantity,
                    item.ReservedQuantity);
                
                _context.InventoryMovements.Add(movement);
                await _reservationRepository.AddAsync(reservation, cancellationToken);
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException ex)
            {
                throw new InvalidOperationException(
                    "The entity was modified by another transaction. Please retry the operation.", ex);
            }
            //await _context.SaveChangesAsync(cancellationToken);

            // Cache in Redis
            var cacheEntry = new ReservationCacheEntry
            {
                ReservationId = reservation.Id,
                InventoryItemId = item.Id,
                StockKey = request.StockKey,
                Quantity = request.Quantity,
                CartId = request.CartId,
                UserId = request.UserId,
                SessionId = request.SessionId,
                CreatedAt = reservation.CreatedAt,
                ExpiresAt = reservation.ExpiresAt,
                CorrelationId = request.CorrelationId
            };

            await _reservationStore.SetAsync(
                reservation.Id,
                cacheEntry,
                TimeSpan.FromMinutes(_settings.ReservationTtlMinutes),
                cancellationToken);

            // Publish event
            await _eventPublisher.PublishInventoryReservedAsync(
                item,
                reservation,
                request.CorrelationId,
                cancellationToken);

            // Notify via SignalR if low stock
            if (item.IsLowStock())
            {
                await _inventoryNotifier.NotifyLowStockAsync(item, cancellationToken);
                await _eventPublisher.PublishLowStockAsync(item, request.CorrelationId, cancellationToken);
            }

            if (item.IsOutOfStock)
            {
                await _inventoryNotifier.NotifyOutOfStockAsync(item, cancellationToken);
                await _eventPublisher.PublishOutOfStockAsync(item, request.CorrelationId, cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);

            _logger.LogInformation("Reserved {Quantity} units for StockKey {StockKey}, ReservationId: {ReservationId}",
                request.Quantity, request.StockKey.ToHashKey(), reservation.Id);

            return new ReservationResult
            {
                Success = true,
                ReservationId = reservation.Id,
                ExpiresAt = reservation.ExpiresAt,
                Message = "Reservation successful"
            };
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(cancellationToken);
            throw new InvalidOperationException(
                "Stock was modified by another transaction. Please retry.");
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(cancellationToken);
            _logger.LogError(ex, "Failed to reserve stock for {StockKey}", request.StockKey.ToHashKey());
            throw;
        }
    }

    public async Task ReleaseReservationAsync(Guid reservationId, string? reason = null,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var reservation = await _reservationRepository.GetByIdAsync(reservationId, cancellationToken);
            if (reservation == null)
            {
                _logger.LogWarning("Reservation {ReservationId} not found", reservationId);
                return;
            }

            if (reservation.IsActive())
            {
                _logger.LogInformation("Reservation {ReservationId} is already {Status}", reservationId, reservation.Status);
                return;
            }

            var item = await _inventoryRepository.GetByIdAsync(reservation.InventoryItemId, cancellationToken);// reservation.InventoryItem;
            if (item == null) throw new Exception("Item not found");
            
            try
            {
                item.Release(reservation.Quantity, reason ?? "Manual release");
                _context.InventoryItems.Update(item);
                
                var movement = new InventoryMovement(
                    item.Id,
                    MovementType.Release,
                    reservation.Quantity,
                    reason,
                    item.AvailableQuantity,
                    item.ReservedQuantity);
                
                _context.InventoryMovements.Add(movement);
                await _reservationRepository.UpdateAsync(reservation, cancellationToken);
                reservation.Release(reason);
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException ex)
            {
                throw new InvalidOperationException(
                    "The entity was modified by another transaction. Please retry the operation.", ex);
            }
            
            
            // Remove from Redis
            await _reservationStore.DeleteAsync(reservationId, cancellationToken);

            // Publish event
            await _eventPublisher.PublishInventoryReleasedAsync(item, reservation, null, cancellationToken);

            // Notify restock
            await _inventoryNotifier.NotifyStockUpdatedAsync(item, cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            _logger.LogInformation("Released reservation {ReservationId}, {Quantity} units returned", reservationId,
                reservation.Quantity);
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(cancellationToken);
            _logger.LogError(ex, "Failed to release reservation {ReservationId}", reservationId);
            throw;
        }
    }

    public async Task CommitReservationAsync(Guid reservationId, string? orderId = null,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var reservation = await _reservationRepository.GetByIdAsync(reservationId, cancellationToken);

            if (reservation == null)
            {
                throw new InvalidOperationException($"Reservation {reservationId} not found");
            }

            if (!reservation.IsActive())
            {
                throw new InvalidOperationException(
                    $"Cannot commit reservation with status: {reservation.Status}");
            }

            if (reservation.IsExpired())
            {
                throw new InvalidOperationException("Cannot commit expired reservation");
            }

            var item = reservation.InventoryItem;

            item.CommitReservation(reservation.Quantity, $"Order {orderId ?? "unknown"}");
            reservation.Commit();

            await _context.SaveChangesAsync(cancellationToken);

            // Remove from Redis
            await _reservationStore.DeleteAsync(reservationId, cancellationToken);

            // Publish event
            await _eventPublisher.PublishInventoryDecrementedAsync(
                item,
                reservation.Quantity,
                orderId,
                reservation.CorrelationId,
                cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            _logger.LogInformation(
                "Committed reservation {ReservationId} for order {OrderId}",
                reservationId,
                orderId);
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(cancellationToken);
            _logger.LogError(ex, "Failed to commit reservation {ReservationId}", reservationId);
            throw;
        }
    }

    public async Task AdjustStockAsync(StockKey stockKey, int delta, string reason, Guid? performedBy = null,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var item = await _inventoryRepository.GetByStockKeyAsync(stockKey, cancellationToken);

            if (item == null)
            {
                throw new InvalidOperationException("Product not found in inventory");
            }

            var previousQty = item.AvailableQuantity;
            item.Adjust(delta, reason);
            
            try
            {
                //await _context.SaveChangesAsync(cancellationToken);
                _context.InventoryItems.Update(item);
                var movement = new InventoryMovement(
                    item.Id,
                    MovementType.Adjustment,
                    delta,
                    reason,
                    item.AvailableQuantity,
                    item.ReservedQuantity);
                
                _context.InventoryMovements.Add(movement);
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException ex)
            {
                throw new InvalidOperationException(
                    "The entity was modified by another transaction. Please retry the operation.", ex);
            }

            //await _context.SaveChangesAsync(cancellationToken);

            await _eventPublisher.PublishInventoryUpdatedAsync(item, previousQty, null, cancellationToken);

            await _inventoryNotifier.NotifyStockUpdatedAsync(item, cancellationToken);

            if (item.IsLowStock())
            {
                await _eventPublisher.PublishLowStockAsync(item, null, cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);

            _logger.LogInformation("Adjusted stock for {StockKey} by {Delta}. Reason: {Reason}", stockKey.ToHashKey(),
                delta, reason);
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(cancellationToken);
            _logger.LogError(ex, "Failed to adjust stock for {StockKey}", stockKey.ToHashKey());
            throw;
        }
    }

    public async Task RestockAsync(StockKey stockKey, int quantity, string reason,
        CancellationToken cancellationToken = default)
    {
        const int maxRetries = 5;
        var attempt = 0;

        while (attempt < maxRetries)
        {
            attempt++;

            _context.ChangeTracker.Clear();

            try
            {
                await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

                try
                {
                    // Load with tracking enabled to get proper RowVersion
                    var item = await _inventoryRepository.GetByStockKeyAsync(stockKey, cancellationToken)
                               ?? throw new InvalidOperationException("Product not found in inventory");

                    var wasOutOfStock = item.IsOutOfStock;

                    item.Restock(quantity, reason);

                    await _eventPublisher.PublishInventoryRestockedAsync(item, quantity, null, cancellationToken);

                    try
                    {
                        //await _context.SaveChangesAsync(cancellationToken);
                        _context.InventoryItems.Update(item);
                        var movement = new InventoryMovement(
                            item.Id,
                            MovementType.Restock,
                            quantity,
                            reason,
                            item.AvailableQuantity,
                            item.ReservedQuantity);
                        _context.InventoryMovements.Add(movement);
                        await _context.SaveChangesAsync(cancellationToken);
                    }
                    catch (DbUpdateConcurrencyException ex)
                    {
                        throw new InvalidOperationException(
                            "The entity was modified by another transaction. Please retry the operation.", ex);
                    }

                    await transaction.CommitAsync(cancellationToken);

                    try
                    {
                        await _inventoryNotifier.NotifyStockUpdatedAsync(item, cancellationToken);

                        if (wasOutOfStock) await _inventoryNotifier.NotifyRestockedAsync(item, cancellationToken);
                    }
                    catch (Exception notifyEx)
                    {
                        _logger.LogWarning(notifyEx, "Failed to send SignalR notification for {StockKey}",
                            stockKey.ToHashKey());
                    }

                    _logger.LogInformation(
                        "Restocked {Quantity} units for {StockKey} (attempt {Attempt})",
                        quantity,
                        stockKey.ToHashKey(),
                        attempt);

                    return; // Success - exit the retry loop
                }
                catch (DbUpdateConcurrencyException)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    throw;
                }
                catch (Exception)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    throw;
                }
            }
            catch (DbUpdateConcurrencyException ex)
            {
                if (attempt >= maxRetries)
                {
                    _logger.LogError(
                        ex,
                        "Failed to restock {StockKey} after {Attempts} attempts due to concurrency conflict",
                        stockKey.ToHashKey(),
                        maxRetries);
                    throw new InvalidOperationException(
                        $"Unable to complete operation after {maxRetries} attempts. Please try again.",
                        ex);
                }

                _logger.LogWarning(
                    "Concurrency conflict on attempt {Attempt}/{MaxRetries} for {StockKey}, retrying...",
                    attempt,
                    maxRetries,
                    stockKey.ToHashKey());

                // Exponential backoff with jitter
                var delayMs = (int)(100 * Math.Pow(2, attempt - 1) + Random.Shared.Next(0, 50));
                await Task.Delay(delayMs, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to restock {StockKey}", stockKey.ToHashKey());
                throw;
            }
        }

        throw new InvalidOperationException($"Failed to restock after {maxRetries} attempts");
    }


    public async Task<InventoryItemDto?> GetInventoryAsync(StockKey stockKey,
        CancellationToken cancellationToken = default)
    {
        var item = await _inventoryRepository.GetByStockKeyAsync(stockKey, cancellationToken);
        return item != null ? MapToDto(item) : null;
    }

    public async Task<List<InventoryItemDto>> GetSellerInventoryAsync(Guid sellerId,
        CancellationToken cancellationToken = default)
    {
        var items = await _inventoryRepository.GetBySellerIdAsync(sellerId, cancellationToken);
        return items.Select(MapToDto).ToList();
    }

    private static InventoryItemDto MapToDto(InventoryItem item)
    {
        return new InventoryItemDto
        {
            Id = item.Id,
            StockKey = item.GetStockKey(),
            AvailableQuantity = item.AvailableQuantity,
            ReservedQuantity = item.ReservedQuantity,
            TotalQuantity = item.GetTotalQuantity(),
            MinimumThreshold = item.MinimumThreshold,
            IsOutOfStock = item.IsOutOfStock,
            IsLowStock = item.IsLowStock(),
            LastUpdatedAt = item.LastUpdatedAt
        };
    }
}

public class InventorySettings
{
    public int ReservationTtlMinutes { get; set; } = 15;
    public int ExpirationCheckIntervalSeconds { get; set; } = 60;
    public int ExpirationBatchSize { get; set; } = 100;
}