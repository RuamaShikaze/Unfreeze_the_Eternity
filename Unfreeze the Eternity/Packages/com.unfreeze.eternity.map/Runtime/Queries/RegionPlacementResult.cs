using System.Collections.Generic;
using System.Collections.ObjectModel;
using Unfreeze.Eternity.Map.Regions;

namespace Unfreeze.Eternity.Map.Queries
{
    /// <summary>
    /// Result of placing a region template at an anchor cell. RawCells contains every template
    /// cell that maps to an existing map cell; EffectiveCells is the subset surviving the
    /// declared obstacle filter.
    /// </summary>
    public sealed class RegionPlacementResult
    {
        internal RegionPlacementResult(
            int anchorCellId,
            int filterOriginCellId,
            RegionObstacleFilter filter,
            List<RegionPlacement> rawCells,
            List<RegionPlacement> effectiveCells)
        {
            AnchorCellId = anchorCellId;
            FilterOriginCellId = filterOriginCellId;
            Filter = filter;
            RawCells = new ReadOnlyCollection<RegionPlacement>(rawCells);
            EffectiveCells = new ReadOnlyCollection<RegionPlacement>(effectiveCells);
        }

        public int AnchorCellId { get; }

        /// <summary>Cell used as the line-of-sight/attack-line origin for obstacle filtering.</summary>
        public int FilterOriginCellId { get; }

        public RegionObstacleFilter Filter { get; }

        public IReadOnlyList<RegionPlacement> RawCells { get; }

        public IReadOnlyList<RegionPlacement> EffectiveCells { get; }

        public int BlockedCount
        {
            get { return RawCells.Count - EffectiveCells.Count; }
        }

        public bool HasBlockedCells
        {
            get { return BlockedCount > 0; }
        }
    }
}
