using System;

namespace Unfreeze.Eternity.Map
{
    /// <summary>
    /// Spatial address of a map cell: a hex coordinate on a plane. Cell identity is the
    /// separate stable <see cref="HexCell.Id"/>; this value is the spatial lookup key.
    /// Planes allow overlapping floors. Ordinary adjacency is always within one plane;
    /// vertical or otherwise special movement is represented by <see cref="MapLink"/>.
    /// </summary>
    [Serializable]
    public readonly struct MapCellPosition : IEquatable<MapCellPosition>, IComparable<MapCellPosition>
    {
        public int Plane { get; }
        public HexCoord Coord { get; }

        public MapCellPosition(int plane, HexCoord coord)
        {
            Plane = plane;
            Coord = coord;
        }

        public int CompareTo(MapCellPosition other)
        {
            int plane = Plane.CompareTo(other.Plane);
            return plane != 0 ? plane : Coord.CompareTo(other.Coord);
        }

        public bool Equals(MapCellPosition other)
        {
            return Plane == other.Plane && Coord.Equals(other.Coord);
        }

        public override bool Equals(object obj)
        {
            return obj is MapCellPosition other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (Plane * 397) ^ Coord.GetHashCode();
            }
        }

        public override string ToString()
        {
            return "plane " + Plane + " " + Coord;
        }

        public static bool operator ==(MapCellPosition left, MapCellPosition right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(MapCellPosition left, MapCellPosition right)
        {
            return !left.Equals(right);
        }
    }
}
