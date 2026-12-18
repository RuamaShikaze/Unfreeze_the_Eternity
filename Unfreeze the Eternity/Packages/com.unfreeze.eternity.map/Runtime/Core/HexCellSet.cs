using System;
using System.Collections;
using System.Collections.Generic;

namespace Unfreeze.Eternity.Map
{
    /// <summary>
    /// Shared "hex cells + per-cell data" container. A map, an enemy attack pattern or any
    /// other arbitrary region can use the same representation without inheriting from a
    /// map type. The set is finite, sparse, mutable during construction and ordered by Q then R.
    /// </summary>
    public sealed class HexCellSet<T> : IReadOnlyDictionary<HexCoord, T>
    {
        private readonly SortedDictionary<HexCoord, T> _cells = new SortedDictionary<HexCoord, T>();

        public HexCellSet()
        {
        }

        public HexCellSet(IEnumerable<HexCellEntry<T>> entries)
        {
            if (entries == null)
            {
                throw new ArgumentNullException(nameof(entries));
            }
            foreach (HexCellEntry<T> entry in entries)
            {
                if (_cells.ContainsKey(entry.Coord))
                {
                    throw new ArgumentException("Duplicate hex coordinate: " + entry.Coord, nameof(entries));
                }
                _cells.Add(entry.Coord, entry.Value);
            }
        }

        public int Count
        {
            get { return _cells.Count; }
        }

        public IEnumerable<HexCoord> Keys
        {
            get { return _cells.Keys; }
        }

        public IEnumerable<T> Values
        {
            get { return _cells.Values; }
        }

        public T this[HexCoord key]
        {
            get { return _cells[key]; }
        }

        public bool ContainsKey(HexCoord key)
        {
            return _cells.ContainsKey(key);
        }

        public bool TryGetValue(HexCoord key, out T value)
        {
            return _cells.TryGetValue(key, out value);
        }

        /// <summary>Adds or replaces the value at a coordinate.</summary>
        public void Set(HexCoord coord, T value)
        {
            _cells[coord] = value;
        }

        /// <summary>Adds a new coordinate; returns false when it already exists.</summary>
        public bool Add(HexCoord coord, T value)
        {
            if (_cells.ContainsKey(coord))
            {
                return false;
            }
            _cells.Add(coord, value);
            return true;
        }

        public bool Remove(HexCoord coord)
        {
            return _cells.Remove(coord);
        }

        public void Clear()
        {
            _cells.Clear();
        }

        public List<HexCoord> ToCoordList()
        {
            return new List<HexCoord>(_cells.Keys);
        }

        public List<HexCellEntry<T>> ToEntries()
        {
            var result = new List<HexCellEntry<T>>(_cells.Count);
            foreach (KeyValuePair<HexCoord, T> cell in _cells)
            {
                result.Add(new HexCellEntry<T>(cell.Key, cell.Value));
            }
            return result;
        }

        public HexCellSet<T> Clone()
        {
            return new HexCellSet<T>(ToEntries());
        }

        public HexCellSet<TResult> Map<TResult>(Func<HexCoord, T, TResult> selector)
        {
            if (selector == null)
            {
                throw new ArgumentNullException(nameof(selector));
            }
            var result = new HexCellSet<TResult>();
            foreach (KeyValuePair<HexCoord, T> cell in _cells)
            {
                result.Set(cell.Key, selector(cell.Key, cell.Value));
            }
            return result;
        }

        public HexCellSet<T> Where(Func<HexCoord, T, bool> predicate)
        {
            if (predicate == null)
            {
                throw new ArgumentNullException(nameof(predicate));
            }
            var result = new HexCellSet<T>();
            foreach (KeyValuePair<HexCoord, T> cell in _cells)
            {
                if (predicate(cell.Key, cell.Value))
                {
                    result.Set(cell.Key, cell.Value);
                }
            }
            return result;
        }

        /// <summary>
        /// Union of two sets. Coordinates in both sets use <paramref name="conflictResolver"/>
        /// with this set's value first and the other set's value second.
        /// </summary>
        public HexCellSet<T> Union(HexCellSet<T> other, Func<T, T, T> conflictResolver)
        {
            if (other == null)
            {
                throw new ArgumentNullException(nameof(other));
            }
            if (conflictResolver == null)
            {
                throw new ArgumentNullException(nameof(conflictResolver));
            }
            var result = new HexCellSet<T>();
            foreach (KeyValuePair<HexCoord, T> cell in _cells)
            {
                result.Set(cell.Key, cell.Value);
            }
            foreach (KeyValuePair<HexCoord, T> cell in other._cells)
            {
                T existing;
                if (result.TryGetValue(cell.Key, out existing))
                {
                    result.Set(cell.Key, conflictResolver(existing, cell.Value));
                }
                else
                {
                    result.Set(cell.Key, cell.Value);
                }
            }
            return result;
        }

        /// <summary>Intersection; values are taken from this set.</summary>
        public HexCellSet<T> Intersect(HexCellSet<T> other)
        {
            if (other == null)
            {
                throw new ArgumentNullException(nameof(other));
            }
            var result = new HexCellSet<T>();
            foreach (KeyValuePair<HexCoord, T> cell in _cells)
            {
                if (other.ContainsKey(cell.Key))
                {
                    result.Set(cell.Key, cell.Value);
                }
            }
            return result;
        }

        /// <summary>Difference; removes coordinates present in other.</summary>
        public HexCellSet<T> Except(HexCellSet<T> other)
        {
            if (other == null)
            {
                throw new ArgumentNullException(nameof(other));
            }
            var result = new HexCellSet<T>();
            foreach (KeyValuePair<HexCoord, T> cell in _cells)
            {
                if (!other.ContainsKey(cell.Key))
                {
                    result.Set(cell.Key, cell.Value);
                }
            }
            return result;
        }

        public HexCellSet<T> Translate(HexCoord offset)
        {
            var result = new HexCellSet<T>();
            foreach (KeyValuePair<HexCoord, T> cell in _cells)
            {
                result.Set(cell.Key + offset, cell.Value);
            }
            return result;
        }

        public static HexCellSet<T> FromCoords(IEnumerable<HexCoord> coords, Func<HexCoord, T> valueFactory)
        {
            if (coords == null)
            {
                throw new ArgumentNullException(nameof(coords));
            }
            if (valueFactory == null)
            {
                throw new ArgumentNullException(nameof(valueFactory));
            }
            var result = new HexCellSet<T>();
            foreach (HexCoord coord in coords)
            {
                if (!result.Add(coord, valueFactory(coord)))
                {
                    throw new ArgumentException("Duplicate hex coordinate: " + coord, nameof(coords));
                }
            }
            return result;
        }

        public static HexCellSet<T> FromDisk(HexCoord center, int radius, Func<HexCoord, int, T> valueFactory)
        {
            if (valueFactory == null)
            {
                throw new ArgumentNullException(nameof(valueFactory));
            }
            IReadOnlyList<HexCoord> coords = HexMath.GetDisk(center, radius);
            var result = new HexCellSet<T>();
            for (int i = 0; i < coords.Count; i++)
            {
                HexCoord coord = coords[i];
                result.Set(coord, valueFactory(coord, HexCoord.Distance(center, coord)));
            }
            return result;
        }

        public static HexCellSet<T> FromEntries(IEnumerable<HexCellEntry<T>> entries)
        {
            return new HexCellSet<T>(entries);
        }

        public IEnumerator<KeyValuePair<HexCoord, T>> GetEnumerator()
        {
            return _cells.GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }
}
