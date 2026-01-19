using InventoryService.Domain.Entities;
using InventoryService.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace InventoryService.Infrastructure.Repositories;

public interface IReservationRepository
{
    Task<StockReservation?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<StockReservation?> GetByIdempotencyKeyAsync(string key, CancellationToken cancellationToken = default);
    Task<List<StockReservation>> GetExpiredReservationsAsync(int batchSize = 100, CancellationToken cancellationToken = default);
    Task<List<StockReservation>> GetActiveReservationsByCartAsync(string cartId, CancellationToken cancellationToken = default);
    Task<List<StockReservation>> GetActiveReservationsByUserAsync(Guid userId, CancellationToken cancellationToken = default);
    Task AddAsync(StockReservation reservation, CancellationToken cancellationToken = default);
    Task UpdateAsync(StockReservation reservation, CancellationToken cancellationToken = default);
}

public class ReservationRepository : IReservationRepository
{
    private readonly InventoryDbContext _context;

    public ReservationRepository(InventoryDbContext context)
    {
        _context = context;
    }

    public async Task<StockReservation?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _context.StockReservations
            .Include(x => x.InventoryItem)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
    }

    public async Task<StockReservation?> GetByIdempotencyKeyAsync(string key, CancellationToken cancellationToken = default)
    {
        return await _context.StockReservations
            .FirstOrDefaultAsync(x => x.IdempotencyKey == key, cancellationToken);
    }

    public async Task<List<StockReservation>> GetExpiredReservationsAsync(int batchSize = 100, CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;

        return await _context.StockReservations
            .Where(x => x.Status == ReservationStatus.Active && x.ExpiresAt < now)
            .OrderBy(x => x.ExpiresAt)
            .Take(batchSize)
            .Include(x => x.InventoryItem)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<StockReservation>> GetActiveReservationsByCartAsync(string cartId, CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;

        return await _context.StockReservations
            .Where(x => x.CartId == cartId &&
                        x.Status == ReservationStatus.Active &&
                        x.ExpiresAt > now)
            .Include(x => x.InventoryItem)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<StockReservation>> GetActiveReservationsByUserAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;

        return await _context.StockReservations
            .Where(x => x.UserId == userId &&
                        x.Status == ReservationStatus.Active &&
                        x.ExpiresAt > now)
            .Include(x => x.InventoryItem)
            .ToListAsync(cancellationToken);
    }

    public async Task AddAsync(StockReservation reservation, CancellationToken cancellationToken = default)
    {
        await _context.StockReservations.AddAsync(reservation, cancellationToken);
    }

    public async Task UpdateAsync(StockReservation reservation, CancellationToken cancellationToken = default)
    {
        _context.StockReservations.Update(reservation);
        await Task.CompletedTask;
    }
}