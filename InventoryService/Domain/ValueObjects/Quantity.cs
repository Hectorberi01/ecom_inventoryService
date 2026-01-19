namespace InventoryService.Domain.ValueObjects;

/// <summary>
/// Value object representing a quantity amount with validation
/// </summary>
public sealed class Quantity : IEquatable<Quantity>, IComparable<Quantity>
{
    public int Value { get; }

    public Quantity(int value)
    {
        if (value < 0)
            throw new ArgumentException("Quantity cannot be negative", nameof(value));

        Value = value;
    }

    public static Quantity Zero => new(0);
    public static Quantity One => new(1);

    public bool IsZero => Value == 0;
    public bool IsPositive => Value > 0;

    public Quantity Add(Quantity other)
        => new(Value + other.Value);

    public Quantity Subtract(Quantity other)
    {
        var result = Value - other.Value;
        if (result < 0)
            throw new InvalidOperationException(
                $"Cannot subtract {other.Value} from {Value}: result would be negative");

        return new Quantity(result);
    }

    public Quantity Multiply(int factor)
    {
        if (factor < 0)
            throw new ArgumentException("Factor cannot be negative", nameof(factor));

        return new Quantity(Value * factor);
    }

    public bool IsSufficientFor(Quantity required) => Value >= required.Value;

    public static implicit operator int(Quantity quantity) => quantity.Value;

    public static Quantity operator +(Quantity left, Quantity right) => left.Add(right);

    public static Quantity operator -(Quantity left, Quantity right) => left.Subtract(right);

    public static bool operator >(Quantity left, Quantity right) => left.Value > right.Value;

    public static bool operator <(Quantity left, Quantity right) => left.Value < right.Value;

    public static bool operator >=(Quantity left, Quantity right) => left.Value >= right.Value;

    public static bool operator <=(Quantity left, Quantity right) => left.Value <= right.Value;

    public bool Equals(Quantity? other) => other is not null && Value == other.Value;

    public override bool Equals(object? obj) => obj is Quantity other && Equals(other);

    public override int GetHashCode() => Value.GetHashCode();

    public int CompareTo(Quantity? other) => other is null ? 1 : Value.CompareTo(other.Value);

    public override string ToString() => Value.ToString();
}