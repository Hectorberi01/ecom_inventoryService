using InventoryService.Domain.Entities;
using InventoryService.Domain.ValueObjects;
using InventoryService.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace InventoryService.Infrastructure.Repositories;

public interface IInventoryRepository
{
    Task<InventoryItem?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<InventoryItem?> GetByStockKeyAsync(StockKey stockKey, CancellationToken cancellationToken = default);
    Task<List<InventoryItem>> GetBySellerIdAsync(Guid sellerId, CancellationToken cancellationToken = default);
    Task<List<InventoryItem>> GetLowStockItemsAsync(Guid sellerId, CancellationToken cancellationToken = default);
    Task<List<InventoryItem>> GetOutOfStockItemsAsync(Guid sellerId, CancellationToken cancellationToken = default);
    Task AddAsync(InventoryItem item, CancellationToken cancellationToken = default);
    Task UpdateAsync(InventoryItem item, CancellationToken cancellationToken = default);
    Task<bool> ExistsAsync(StockKey stockKey, CancellationToken cancellationToken = default);
    Task SaveChangesAsync( CancellationToken cancellationToken = default);
}

public class InventoryRepository : IInventoryRepository
{
    private readonly InventoryDbContext _context;

    public InventoryRepository(InventoryDbContext context)
    {
        _context = context;
    }

    public async Task<InventoryItem?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _context.InventoryItems
            .Include(x => x.Reservations.Where(r => r.Status == ReservationStatus.Active))
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
    }

    public async Task<InventoryItem?> GetByStockKeyAsync(StockKey stockKey, CancellationToken cancellationToken = default)
    {
        var optionsJson = SerializeOptions(stockKey.Options);
        var stockKeyHash = stockKey.ToHashKey();
        Console.WriteLine($"GetByStockKeyAsync stockKeyHash {stockKeyHash}");
        
        return await _context.InventoryItems
            .Include(x => x.Reservations.Where(r => r.Status == ReservationStatus.Active))
            .FirstOrDefaultAsync(x =>
                x.SellerId == stockKey.SellerId &&
                x.ProductId == stockKey.ProductId &&
                x.VariantId == stockKey.VariantId &&
                x.StockKeyHash == stockKeyHash,
                cancellationToken);
    }

    public async Task<List<InventoryItem>> GetBySellerIdAsync(Guid sellerId, CancellationToken cancellationToken = default)
    {
        return await _context.InventoryItems
            .AsNoTracking()
            .Where(x => x.SellerId == sellerId)
            .OrderByDescending(x => x.LastUpdatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<InventoryItem>> GetLowStockItemsAsync(Guid sellerId, CancellationToken cancellationToken = default)
    {
        return await _context.InventoryItems
            .AsNoTracking()
            .Where(x => x.SellerId == sellerId &&
                        x.AvailableQuantity <= x.MinimumThreshold &&
                        x.AvailableQuantity > 0)
            .OrderBy(x => x.AvailableQuantity)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<InventoryItem>> GetOutOfStockItemsAsync(Guid sellerId, CancellationToken cancellationToken = default)
    {
        return await _context.InventoryItems
            .AsNoTracking()
            .Where(x => x.SellerId == sellerId && x.IsOutOfStock)
            .OrderByDescending(x => x.LastUpdatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task AddAsync(InventoryItem item, CancellationToken cancellationToken = default)
    {
        await _context.InventoryItems.AddAsync(item, cancellationToken);
    }

    public async Task UpdateAsync(InventoryItem item, CancellationToken cancellationToken = default)
    {
        _context.InventoryItems.Update(item);
        await Task.CompletedTask;
    }

    public async Task<bool> ExistsAsync(StockKey stockKey, CancellationToken cancellationToken = default)
    {
        var optionsJson = SerializeOptions(stockKey.Options);

        return await _context.InventoryItems
            .AsNoTracking()
            .AnyAsync(x =>
                x.SellerId == stockKey.SellerId &&
                x.ProductId == stockKey.ProductId &&
                x.VariantId == stockKey.VariantId &&
                x.OptionsJson == optionsJson,
                cancellationToken);
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        await _context.SaveChangesAsync(cancellationToken);
    }

    private static string SerializeOptions(IReadOnlyList<OptionSelection> options)
    {
        if (!options.Any()) return "[]";
        return System.Text.Json.JsonSerializer.Serialize(options);
    }
}