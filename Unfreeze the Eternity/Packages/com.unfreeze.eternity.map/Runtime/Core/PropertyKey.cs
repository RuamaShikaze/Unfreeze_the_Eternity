using System;

namespace Unfreeze.Eternity.Map
{
    /// <summary>
    /// Stable identifier for an extensible cell/map property. Keys are data, not a closed enum:
    /// new properties can be introduced without changing this package.
    /// </summary>
    [Serializable]
    public readonly struct PropertyKey : IEquatable<PropertyKey>, IComparable<PropertyKey>
    {
        public string Value { get; }

        public PropertyKey(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException("A property key must be a non-empty string.", nameof(value));
            }
            Value = value;
        }

        public bool Equals(PropertyKey other)
        {
            return string.Equals(Value, other.Value, StringComparison.Ordinal);
        }

        public override bool Equals(object obj)
        {
            return obj is PropertyKey other && Equals(other);
        }

        public override int GetHashCode()
        {
            return Value == null ? 0 : StringComparer.Ordinal.GetHashCode(Value);
        }

        public int CompareTo(PropertyKey other)
        {
            return string.CompareOrdinal(Value, other.Value);
        }

        public override string ToString()
        {
            return Value ?? string.Empty;
        }

        public static bool operator ==(PropertyKey left, PropertyKey right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(PropertyKey left, PropertyKey right)
        {
            return !left.Equals(right);
        }
    }
}
