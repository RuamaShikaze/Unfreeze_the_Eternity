using System;
using System.Collections.Generic;

namespace Unfreeze.Eternity.Map
{
    /// <summary>
    /// Deterministically ordered bag of typed, extensible properties. It is mutable; cells,
    /// links, slots and maps each own their own bag. Type errors are reported when a
    /// typed getter reads a value of another kind.
    /// </summary>
    public sealed class PropertyBag : IEnumerable<KeyValuePair<PropertyKey, PropertyValue>>
    {
        private readonly SortedDictionary<PropertyKey, PropertyValue> _values =
            new SortedDictionary<PropertyKey, PropertyValue>();

        public PropertyBag()
        {
        }

        public PropertyBag(IEnumerable<KeyValuePair<PropertyKey, PropertyValue>> entries)
        {
            if (entries == null)
            {
                throw new ArgumentNullException(nameof(entries));
            }
            foreach (KeyValuePair<PropertyKey, PropertyValue> entry in entries)
            {
                ValidateKey(entry.Key);
                if (_values.ContainsKey(entry.Key))
                {
                    throw new ArgumentException("Duplicate property key: " + entry.Key, nameof(entries));
                }
                _values.Add(entry.Key, entry.Value);
            }
        }

        public int Count
        {
            get { return _values.Count; }
        }

        public bool IsEmpty
        {
            get { return _values.Count == 0; }
        }

        public IEnumerable<PropertyKey> Keys
        {
            get { return _values.Keys; }
        }

        public IEnumerable<KeyValuePair<PropertyKey, PropertyValue>> Entries
        {
            get { return _values; }
        }

        public bool ContainsKey(PropertyKey key)
        {
            ValidateKey(key);
            return _values.ContainsKey(key);
        }

        public bool TryGetValue(PropertyKey key, out PropertyValue value)
        {
            ValidateKey(key);
            return _values.TryGetValue(key, out value);
        }

        public PropertyValue Get(PropertyKey key)
        {
            ValidateKey(key);
            PropertyValue value;
            if (!_values.TryGetValue(key, out value))
            {
                throw new KeyNotFoundException("Property key not found: " + key);
            }
            return value;
        }

        public bool GetBoolean(PropertyKey key, bool fallback)
        {
            PropertyValue value;
            return TryGetValue(key, out value) ? value.AsBoolean() : fallback;
        }

        public int GetInteger(PropertyKey key, int fallback)
        {
            PropertyValue value;
            return TryGetValue(key, out value) ? value.AsInteger() : fallback;
        }

        public double GetNumber(PropertyKey key, double fallback)
        {
            PropertyValue value;
            return TryGetValue(key, out value) ? value.AsNumber() : fallback;
        }

        public string GetText(PropertyKey key, string fallback)
        {
            PropertyValue value;
            return TryGetValue(key, out value) ? value.AsText() : fallback;
        }

        public void Set(PropertyKey key, PropertyValue value)
        {
            ValidateKey(key);
            _values[key] = value;
        }

        public void SetBoolean(PropertyKey key, bool value)
        {
            Set(key, PropertyValue.FromBoolean(value));
        }

        public void SetInteger(PropertyKey key, int value)
        {
            Set(key, PropertyValue.FromInteger(value));
        }

        public void SetNumber(PropertyKey key, double value)
        {
            Set(key, PropertyValue.FromNumber(value));
        }

        public void SetText(PropertyKey key, string value)
        {
            Set(key, PropertyValue.FromText(value));
        }

        public bool Remove(PropertyKey key)
        {
            ValidateKey(key);
            return _values.Remove(key);
        }

        public void Clear()
        {
            _values.Clear();
        }

        public PropertyBag Clone()
        {
            return new PropertyBag(_values);
        }

        public IEnumerator<KeyValuePair<PropertyKey, PropertyValue>> GetEnumerator()
        {
            return _values.GetEnumerator();
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }

        private static void ValidateKey(PropertyKey key)
        {
            if (string.IsNullOrWhiteSpace(key.Value))
            {
                throw new ArgumentException("A property key must be a non-empty string.", nameof(key));
            }
        }
    }
}
