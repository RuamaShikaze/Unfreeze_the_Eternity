using System;
using System.Collections.Generic;
using Unfreeze.Eternity.Map.Regions;

namespace Unfreeze.Eternity.Map.Queries
{
    /// <summary>
    /// Resolves region templates onto maps. Region coordinates are relative to the anchor cell;
    /// enemy attacks, action ranges and other region consumers can reuse this placement step.
    /// Obstacle filtering is optional and can use a different origin cell from the anchor (for
    /// example an action whose area is centered on a target but must still check the actor's line
    /// of sight).
    /// </summary>
    public static class RegionPlacementQuery
    {
        public static RegionPlacementResult Resolve(
            HexMap map,
            RegionDefinition region,
            int anchorCellId,
            RegionObstacleFilter? filterOverride = null,
            int? filterOriginCellId = null,
            bool includeNonPlayable = false)
        {
            if (map == null)
            {
                throw new ArgumentNullException(nameof(map));
            }
            if (region == null)
            {
                throw new ArgumentNullException(nameof(region));
            }

            HexCell anchor = map.GetCell(anchorCellId);
            RegionObstacleFilter filter = filterOverride ?? region.ObstacleFilter;
            int effectiveOriginId = filterOriginCellId ?? anchorCellId;
            if (filter != RegionObstacleFilter.None && filterOriginCellId.HasValue)
            {
                HexCell filterOrigin = map.GetCell(effectiveOriginId);
                if (filterOrigin.Plane != anchor.Plane)
                {
                    throw new ArgumentException(
                        "The filter origin cell must be on the same plane as the anchor cell.",
                        nameof(filterOriginCellId));
                }
            }

            var raw = new List<RegionPlacement>();
            foreach (KeyValuePair<HexCoord, RegionCellData> entry in region.Cells)
            {
                HexCoord targetCoord = new HexCoord(
                    anchor.Coord.Q + entry.Key.Q,
                    anchor.Coord.R + entry.Key.R);
                HexCell targetCell;
                if (!map.TryGetCellAt(targetCoord, anchor.Plane, out targetCell))
                {
                    continue;
                }
                if (!includeNonPlayable && !targetCell.IsPlayable)
                {
                    continue;
                }
                raw.Add(new RegionPlacement(entry.Key, targetCoord, targetCell.Id, entry.Value));
            }

            List<RegionPlacement> effective;
            if (filter == RegionObstacleFilter.None || raw.Count == 0)
            {
                effective = new List<RegionPlacement>(raw);
            }
            else
            {
                effective = new List<RegionPlacement>();
                HexLineQueryOptions options = filter == RegionObstacleFilter.AttackRange
                    ? HexLineQueryOptions.AttackRange
                    : HexLineQueryOptions.LineOfSight;
                for (int i = 0; i < raw.Count; i++)
                {
                    RegionPlacement placement = raw[i];
                    if (LineOfSightQuery.HasLineToCoordinate(
                        map,
                        effectiveOriginId,
                        placement.MapCoord,
                        anchor.Plane,
                        options))
                    {
                        effective.Add(placement);
                    }
                }
            }

            return new RegionPlacementResult(
                anchorCellId,
                effectiveOriginId,
                filter,
                raw,
                effective);
        }

        public static IReadOnlyList<RegionPlacement> ResolveEffective(
            HexMap map,
            RegionDefinition region,
            int anchorCellId,
            RegionObstacleFilter? filterOverride = null,
            int? filterOriginCellId = null,
            bool includeNonPlayable = false)
        {
            return Resolve(
                map,
                region,
                anchorCellId,
                filterOverride,
                filterOriginCellId,
                includeNonPlayable).EffectiveCells;
        }
    }
}
