//using InventoryService.Application.Configuration;
using InventoryService.Application.Services;
using InventoryService.Infrastructure.Repositories;


namespace InventoryService.Infrastructure.Service;

/// <summary>
/// Background service that automatically releases expired stock reservations
/// Runs periodically to check for reservations that have exceeded their TTL
/// </summary>
public class ReservationExpirationService : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<ReservationExpirationService> _logger;
    private readonly InventorySettings _settings;

    public ReservationExpirationService(
        IServiceProvider serviceProvider,
        ILogger<ReservationExpirationService> logger,
        InventorySettings settings)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
        _settings = settings;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "Reservation Expiration Service starting. Check interval: {Interval}s, Batch size: {BatchSize}",
            _settings.ExpirationCheckIntervalSeconds,
            _settings.ExpirationBatchSize);

        // Wait a bit on startup to allow the database to be ready
        await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessExpiredReservationsAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing expired reservations");
            }

            await Task.Delay(
                TimeSpan.FromSeconds(_settings.ExpirationCheckIntervalSeconds),
                stoppingToken);
        }

        _logger.LogInformation("Reservation Expiration Service stopped");
    }

    private async Task ProcessExpiredReservationsAsync(CancellationToken cancellationToken)
    {
        using var scope = _serviceProvider.CreateScope();
        var reservationRepository = scope.ServiceProvider.GetRequiredService<IReservationRepository>();
        var inventoryService = scope.ServiceProvider.GetRequiredService<IInventoryService>();

        // Get expired reservations
        var expired = await reservationRepository.GetExpiredReservationsAsync(
            _settings.ExpirationBatchSize,
            cancellationToken);

        if (!expired.Any())
        {
            _logger.LogDebug("No expired reservations found");
            return;
        }

        _logger.LogInformation(
            "Found {Count} expired reservations to process",
            expired.Count);

        var successCount = 0;
        var errorCount = 0;

        foreach (var reservation in expired)
        {
            try
            {
                var timeExpired = DateTimeOffset.UtcNow - reservation.ExpiresAt;

                _logger.LogInformation(
                    "Releasing expired reservation {ReservationId} for product {ProductId}. " +
                    "Expired {Minutes} minutes ago. Quantity: {Quantity}",
                    reservation.Id,
                    reservation.InventoryItem.ProductId,
                    (int)timeExpired.TotalMinutes,
                    reservation.Quantity);

                await inventoryService.ReleaseReservationAsync(
                    reservation.Id,
                    "TTL expired",
                    cancellationToken);

                successCount++;
            }
            catch (Exception ex)
            {
                errorCount++;
                _logger.LogError(
                    ex,
                    "Failed to release expired reservation {ReservationId}",
                    reservation.Id);
            }
        }

        _logger.LogInformation(
            "Processed {Total} expired reservations. Success: {Success}, Errors: {Errors}",
            expired.Count,
            successCount,
            errorCount);

        // Log statistics
        if (expired.Any())
        {
            var avgTimeExpired = expired.Average(r => (DateTimeOffset.UtcNow - r.ExpiresAt).TotalMinutes);
            var maxTimeExpired = expired.Max(r => (DateTimeOffset.UtcNow - r.ExpiresAt).TotalMinutes);

            _logger.LogInformation(
                "Expiration statistics - Avg: {Avg:F2} minutes, Max: {Max:F2} minutes",
                avgTimeExpired,
                maxTimeExpired);
        }
    }
}