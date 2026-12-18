using System;

namespace Unfreeze.Eternity.Map
{
    /// <summary>
    /// A cell on a map. Identity is the stable integer <see cref="Id"/>; placement is the
    /// coordinate plus plane. All gameplay attributes live in the extensible
    /// <see cref="Properties"/> bag, whose standard keys are defined by
    /// <see cref="CellPropertyKeys"/>.
    /// </summary>
    public sealed class HexCell
    {
        internal HexCell(int id, HexCoord coord, int plane, PropertyBag properties)
        {
            if (id <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(id), id, "Cell ids must be positive.");
            }
            Id = id;
            Coord = coord;
            Plane = plane;
            Properties = properties ?? new PropertyBag();
        }

        public int Id { get; }

        public HexCoord Coord { get; private set; }

        public int Plane { get; private set; }

        public MapCellPosition Position
        {
            get { return new MapCellPosition(Plane, Coord); }
        }

        /// <summary>Extensible per-cell properties. Convenience properties below read this bag.</summary>
        public PropertyBag Properties { get; }

        public string TerrainId
        {
            get { return Properties.GetText(CellPropertyKeys.Terrain, string.Empty); }
        }

        public bool IsPlayable
        {
            get { return Properties.GetBoolean(CellPropertyKeys.Playable, true); }
        }

        public bool IsPassable
        {
            get { return Properties.GetBoolean(CellPropertyKeys.Passable, true); }
        }

        public int MoveCost
        {
            get { return Properties.GetInteger(CellPropertyKeys.MoveCost, 1); }
        }

        public bool BlocksLineOfSight
        {
            get { return Properties.GetBoolean(CellPropertyKeys.BlocksLineOfSight, false); }
        }

        public bool BlocksAttackRange
        {
            get { return Properties.GetBoolean(CellPropertyKeys.BlocksAttackRange, false); }
        }

        public int Elevation
        {
            get { return Properties.GetInteger(CellPropertyKeys.Elevation, 0); }
        }

        public int Cover
        {
            get { return Properties.GetInteger(CellPropertyKeys.Cover, 0); }
        }

        internal void SetPosition(HexCoord coord, int plane)
        {
            Coord = coord;
            Plane = plane;
        }

        public override string ToString()
        {
            return "Cell #" + Id + " " + Position;
        }
    }
}
