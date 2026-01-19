using System.Text.Json.Serialization;

namespace InventoryService.Domain.ValueObjects;

/// <summary>
/// Represents the unique identifier for a stock item.
/// Two stocks are distinct if SellerId, ProductId, VariantId, or any Option differs.
/// </summary>
public sealed class StockKey : IEquatable<StockKey>
{
    public Guid SellerId { get; }
    public Guid ProductId { get; }
    public Guid? VariantId { get; }
    public IReadOnlyList<OptionSelection> Options { get; }

    [JsonConstructor]
    public StockKey(Guid sellerId, Guid productId, Guid? variantId = null,IReadOnlyList<OptionSelection>? options = null)
    {
        if (sellerId == Guid.Empty)
            throw new ArgumentException("SellerId cannot be empty", nameof(sellerId));

        if (productId == Guid.Empty)
            throw new ArgumentException("ProductId cannot be empty", nameof(productId));

        SellerId = sellerId;
        ProductId = productId;
        VariantId = variantId;
        Options = options?.OrderBy(o => o.OptionId).ToList() ?? new List<OptionSelection>();
    }

    /// <summary>
    /// Generates a deterministic hash key for caching and comparison
    /// </summary>
    public string ToHashKey()
    {
        var parts = new List<string>
        {
            $"seller:{SellerId}",
            $"product:{ProductId}"
        };

        if (VariantId.HasValue)
            parts.Add($"variant:{VariantId.Value}");

        if (Options.Any())
        {
            var optionsPart = string.Join("|",
                Options
                    .OrderBy(o => o.OptionId)
                    .ThenBy(o => o.OptionValueId ?? Guid.Empty)
                    .Select(o =>
                    {
                        var value =
                            o.OptionValueId?.ToString()
                            ?? o.OptionValue
                            ?? throw new InvalidOperationException(
                                $"Option {o.OptionId} must have either OptionValueId or OptionValue");

                        return $"{o.OptionId}:{value}";
                    }));

            parts.Add($"options:{optionsPart}");
        }

        return string.Join(":", parts);
    }

    public bool Equals(StockKey? other)
    {
        if (other is null) return false;
        if (ReferenceEquals(this, other)) return true;

        return SellerId == other.SellerId
               && ProductId == other.ProductId
               && VariantId == other.VariantId
               && Options.SequenceEqual(other.Options);
    }

    public override bool Equals(object? obj)
        => obj is StockKey other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(SellerId);
        hash.Add(ProductId);
        hash.Add(VariantId);

        foreach (var option in Options.OrderBy(o => o.OptionId))
        {
            hash.Add(option);
        }

        return hash.ToHashCode();
    }

    public static bool operator ==(StockKey? left, StockKey? right)
        => Equals(left, right);

    public static bool operator !=(StockKey? left, StockKey? right)
        => !Equals(left, right);

    public override string ToString() => ToHashKey();
}