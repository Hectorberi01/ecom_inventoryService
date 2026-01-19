using System.Text.Json.Serialization;

namespace InventoryService.Domain.ValueObjects;

/// <summary>
/// Represents a single option selection for a stock item (e.g., Size: Large, Color: Red)
/// </summary>
public sealed class OptionSelection : IEquatable<OptionSelection>
{
    /// <summary>
    /// Unique identifier for the option (required)
    /// </summary>
    public Guid OptionId { get; }

    /// <summary>
    /// Optional code for the option (e.g., "size", "color")
    /// </summary>
    public string? OptionCode { get; }

    /// <summary>
    /// Value identifier (preferred if available)
    /// </summary>
    public Guid? OptionValueId { get; }

    /// <summary>
    /// String value (fallback or simple cases)
    /// </summary>
    public string? OptionValue { get; }

    [JsonConstructor]
    public OptionSelection(
        Guid optionId,
        string? optionCode = null,
        Guid? optionValueId = null,
        string? optionValue = null)
    {
        if (optionId == Guid.Empty)
            throw new ArgumentException("OptionId is required", nameof(optionId));

        if (!optionValueId.HasValue && string.IsNullOrWhiteSpace(optionValue))
            throw new ArgumentException("Either OptionValueId or OptionValue must be provided");

        OptionId = optionId;
        OptionCode = optionCode;
        OptionValueId = optionValueId;
        OptionValue = optionValue;
    }

    public bool Equals(OptionSelection? other)
    {
        if (other is null) return false;
        if (ReferenceEquals(this, other)) return true;

        return OptionId == other.OptionId
               && OptionValueId == other.OptionValueId
               && OptionValue == other.OptionValue;
    }

    public override bool Equals(object? obj)
        => obj is OptionSelection other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(OptionId, OptionValueId, OptionValue);

    public static bool operator ==(OptionSelection? left, OptionSelection? right) => Equals(left, right);

    public static bool operator !=(OptionSelection? left, OptionSelection? right) => !Equals(left, right);

    public override string ToString()
    {
        var value = OptionValueId?.ToString() ?? OptionValue;
        return OptionCode != null
            ? $"{OptionCode}:{value}"
            : $"{OptionId}:{value}";
    }
}