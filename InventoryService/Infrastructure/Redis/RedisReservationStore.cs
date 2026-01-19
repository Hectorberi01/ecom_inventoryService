using InventoryService.Domain.ValueObjects;
using StackExchange.Redis;
using System.Text.Json;

namespace InventoryService.Infrastructure.Redis;

public interface IReservationStore
{
    Task<ReservationCacheEntry?> GetAsync(Guid reservationId, CancellationToken cancellationToken = default);
    Task SetAsync(Guid reservationId, ReservationCacheEntry entry, TimeSpan ttl, CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(Guid reservationId, CancellationToken cancellationToken = default);
    Task<bool> ExistsAsync(Guid reservationId, CancellationToken cancellationToken = default);
    Task<TimeSpan?> GetTimeToLiveAsync(Guid reservationId, CancellationToken cancellationToken = default);
}

public class RedisReservationStore : IReservationStore
{
    private readonly IConnectionMultiplexer _redis;
    private readonly IDatabase _database;
    private const string KeyPrefix = "reservation:";

    public RedisReservationStore(IConnectionMultiplexer redis)
    {
        _redis = redis;
        _database = redis.GetDatabase();
    }

    public async Task<ReservationCacheEntry?> GetAsync(
        Guid reservationId,
        CancellationToken cancellationToken = default)
    {
        var key = GetKey(reservationId);
        var value = await _database.StringGetAsync(key);

        if (value.IsNullOrEmpty)
            return null;

        return JsonSerializer.Deserialize<ReservationCacheEntry>(value!);
    }

    public async Task SetAsync(Guid reservationId, ReservationCacheEntry entry, TimeSpan ttl, CancellationToken cancellationToken = default)
    {
        var key = GetKey(reservationId);
        var value = JsonSerializer.Serialize(entry);

        await _database.StringSetAsync(key, value, ttl);
    }

    public async Task<bool> DeleteAsync(
        Guid reservationId,
        CancellationToken cancellationToken = default)
    {
        var key = GetKey(reservationId);
        return await _database.KeyDeleteAsync(key);
    }

    public async Task<bool> ExistsAsync(
        Guid reservationId,
        CancellationToken cancellationToken = default)
    {
        var key = GetKey(reservationId);
        return await _database.KeyExistsAsync(key);
    }

    public async Task<TimeSpan?> GetTimeToLiveAsync(
        Guid reservationId,
        CancellationToken cancellationToken = default)
    {
        var key = GetKey(reservationId);
        return await _database.KeyTimeToLiveAsync(key);
    }

    private static string GetKey(Guid reservationId) => $"{KeyPrefix}{reservationId}";
}

/// <summary>
/// Minimal cache entry for Redis reservation storage
/// </summary>
public class ReservationCacheEntry
{
    public Guid ReservationId { get; set; }
    public Guid InventoryItemId { get; set; }
    public StockKey StockKey { get; set; } = null!;
    public int Quantity { get; set; }
    public string? CartId { get; set; }
    public Guid? UserId { get; set; }
    public string? SessionId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public string? CorrelationId { get; set; }
}