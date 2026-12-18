using System;

namespace Unfreeze.Eternity.Map
{
    public enum PropertyValueKind
    {
        Boolean = 0,
        Integer = 1,
        Number = 2,
        Text = 3
    }

    /// <summary>
    /// Tagged property value. Boolean, integer, floating point and text cover the initial
    /// data-driven properties. New keys never require a new value type.
    /// </summary>
    [Serializable]
    public readonly struct PropertyValue : IEquatable<PropertyValue>
    {
        private readonly PropertyValueKind _kind;
        private readonly long _integer;
        private readonly double _number;
        private readonly string _text;

        private PropertyValue(PropertyValueKind kind, long integer, double number, string text)
        {
            _kind = kind;
            _integer = integer;
            _number = number;
            _text = text ?? string.Empty;
        }

        public PropertyValueKind Kind
        {
            get { return _kind; }
        }

        public static PropertyValue FromBoolean(bool value)
        {
            return new PropertyValue(PropertyValueKind.Boolean, value ? 1L : 0L, 0d, null);
        }

        public static PropertyValue FromInteger(int value)
        {
            return new PropertyValue(PropertyValueKind.Integer, value, 0d, null);
        }

        public static PropertyValue FromNumber(double value)
        {
            return new PropertyValue(PropertyValueKind.Number, 0L, value, null);
        }

        public static PropertyValue FromText(string value)
        {
            return new PropertyValue(PropertyValueKind.Text, 0L, 0d, value);
        }

        public bool AsBoolean()
        {
            if (_kind != PropertyValueKind.Boolean)
            {
                throw Mismatch("Boolean");
            }
            return _integer != 0L;
        }

        public int AsInteger()
        {
            if (_kind != PropertyValueKind.Integer)
            {
                throw Mismatch("Integer");
            }
            if (_integer < int.MinValue || _integer > int.MaxValue)
            {
                throw new InvalidOperationException("The stored integer is outside the Int32 range.");
            }
            return (int)_integer;
        }

        public double AsNumber()
        {
            if (_kind != PropertyValueKind.Number)
            {
                throw Mismatch("Number");
            }
            return _number;
        }

        public string AsText()
        {
            if (_kind != PropertyValueKind.Text)
            {
                throw Mismatch("Text");
            }
            return _text ?? string.Empty;
        }

        public bool TryGetBoolean(out bool value)
        {
            if (_kind == PropertyValueKind.Boolean)
            {
                value = _integer != 0L;
                return true;
            }
            value = false;
            return false;
        }

        public bool TryGetInteger(out int value)
        {
            if (_kind == PropertyValueKind.Integer && _integer >= int.MinValue && _integer <= int.MaxValue)
            {
                value = (int)_integer;
                return true;
            }
            value = 0;
            return false;
        }

        public bool TryGetNumber(out double value)
        {
            if (_kind == PropertyValueKind.Number)
            {
                value = _number;
                return true;
            }
            value = 0d;
            return false;
        }

        public bool TryGetText(out string value)
        {
            if (_kind == PropertyValueKind.Text)
            {
                value = _text ?? string.Empty;
                return true;
            }
            value = null;
            return false;
        }

        public bool Equals(PropertyValue other)
        {
            if (_kind != other._kind)
            {
                return false;
            }
            switch (_kind)
            {
                case PropertyValueKind.Boolean:
                case PropertyValueKind.Integer:
                    return _integer == other._integer;
                case PropertyValueKind.Number:
                    return _number.Equals(other._number);
                case PropertyValueKind.Text:
                    return string.Equals(_text ?? string.Empty, other._text ?? string.Empty, StringComparison.Ordinal);
                default:
                    return false;
            }
        }

        public override bool Equals(object obj)
        {
            return obj is PropertyValue other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = (int)_kind * 397;
                switch (_kind)
                {
                    case PropertyValueKind.Boolean:
                    case PropertyValueKind.Integer:
                        return hash ^ _integer.GetHashCode();
                    case PropertyValueKind.Number:
                        return hash ^ _number.GetHashCode();
                    case PropertyValueKind.Text:
                        return hash ^ StringComparer.Ordinal.GetHashCode(_text ?? string.Empty);
                    default:
                        return hash;
                }
            }
        }

        public override string ToString()
        {
            switch (_kind)
            {
                case PropertyValueKind.Boolean:
                    return _integer != 0L ? "true" : "false";
                case PropertyValueKind.Integer:
                    return _integer.ToString();
                case PropertyValueKind.Number:
                    return _number.ToString("R");
                case PropertyValueKind.Text:
                    return _text ?? string.Empty;
                default:
                    return string.Empty;
            }
        }

        private InvalidOperationException Mismatch(string requested)
        {
            return new InvalidOperationException(
                "Property value is " + _kind + " but " + requested + " was requested.");
        }

        public static implicit operator PropertyValue(bool value)
        {
            return FromBoolean(value);
        }

        public static implicit operator PropertyValue(int value)
        {
            return FromInteger(value);
        }

        public static implicit operator PropertyValue(double value)
        {
            return FromNumber(value);
        }

        public static implicit operator PropertyValue(string value)
        {
            return FromText(value);
        }

        public static bool operator ==(PropertyValue left, PropertyValue right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(PropertyValue left, PropertyValue right)
        {
            return !left.Equals(right);
        }
    }
}
