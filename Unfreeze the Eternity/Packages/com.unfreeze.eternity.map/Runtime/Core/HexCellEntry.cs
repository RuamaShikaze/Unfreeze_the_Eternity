using System;

namespace Unfreeze.Eternity.Map
{
    /// <summary>
    /// One coordinate/value pair. This is the neutral exchange shape for serializers and
    /// for constructing a <see cref="HexCellSet{T}"/> from external region data.
    /// </summary>
    [Serializable]
    public readonly struct HexCellEntry<T>
    {
        public HexCoord Coord { get; }
        public T Value { get; }

        public HexCellEntry(HexCoord coord, T value)
        {
            Coord = coord;
            Value = value;
        }
    }
}
