using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Unfreeze.Eternity.Map.Regions
{
    /// <summary>
    /// Per-cell payload of a region template. Values are ordered: a consumer may interpret a
    /// sequence as multiple chronological damage segments, a single weight, etc. Arbitrary
    /// additional semantics belong in the extensible property bag.
    /// </summary>
    public sealed class RegionCellData
    {
        private readonly List<double> _values = new List<double>();
        private readonly ReadOnlyCollection<double> _valuesView;

        public RegionCellData()
        {
            _valuesView = _values.AsReadOnly();
        }

        public IReadOnlyList<double> Values
        {
            get { return _valuesView; }
        }

        public PropertyBag Properties { get; } = new PropertyBag();

        public int ValueCount
        {
            get { return _values.Count; }
        }

        public void AddValue(double value)
        {
            _values.Add(value);
        }

        public void SetValue(int index, double value)
        {
            _values[index] = value;
        }

        public void RemoveValueAt(int index)
        {
            _values.RemoveAt(index);
        }

        public void SetValues(IEnumerable<double> values)
        {
            if (values == null)
            {
                throw new ArgumentNullException(nameof(values));
            }
            _values.Clear();
            _values.AddRange(values);
        }

        public void ClearValues()
        {
            _values.Clear();
        }

        public RegionCellData Clone()
        {
            var clone = new RegionCellData();
            clone.SetValues(_values);
            foreach (KeyValuePair<PropertyKey, PropertyValue> entry in Properties)
            {
                clone.Properties.Set(entry.Key, entry.Value);
            }
            return clone;
        }
    }
}
