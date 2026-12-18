using Unfreeze.Eternity.Map.Regions;

namespace Unfreeze.Eternity.Map.Queries
{
    /// <summary>One region cell resolved onto an existing map cell.</summary>
    public readonly struct RegionPlacement
    {
        public RegionPlacement(
            HexCoord regionCoord,
            HexCoord mapCoord,
            int mapCellId,
            RegionCellData data)
        {
            RegionCoord = regionCoord;
            MapCoord = mapCoord;
            MapCellId = mapCellId;
            Data = data;
        }

        /// <summary>Coordinate relative to the region anchor/origin.</summary>
        public HexCoord RegionCoord { get; }

        public HexCoord MapCoord { get; }

        public int MapCellId { get; }

        public RegionCellData Data { get; }

        public override string ToString()
        {
            return RegionCoord + " -> map cell #" + MapCellId + " " + MapCoord;
        }
    }
}
