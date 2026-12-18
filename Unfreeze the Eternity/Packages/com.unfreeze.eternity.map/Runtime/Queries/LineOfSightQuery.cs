using System;
using System.Collections.Generic;

namespace Unfreeze.Eternity.Map.Queries
{
    /// <summary>
    /// Straight-line visibility and attack-range clipping. A straight hex line is traced from
    /// the origin; intermediate cells whose blocking predicate is true hide the target.
    /// This is a line-of-sight approximation on the cell graph, not continuous 3D occlusion.
    /// Cross-plane lines are not defined and return false / filter out candidates.
    /// </summary>
    public static class LineOfSightQuery
    {
        public static bool HasLineOfSight(HexMap map, int fromCellId, int toCellId)
        {
            return HasLine(map, fromCellId, toCellId, HexLineQueryOptions.LineOfSight);
        }

        public static bool HasLineOfAttack(HexMap map, int fromCellId, int toCellId)
        {
            return HasLine(map, fromCellId, toCellId, HexLineQueryOptions.AttackRange);
        }

        public static bool HasLine(
            HexMap map,
            int fromCellId,
            int toCellId,
            HexLineQueryOptions options = null)
        {
            ValidateMap(map);
            HexCell origin = map.GetCell(fromCellId);
            HexCell target = map.GetCell(toCellId);
            if (origin.Plane != target.Plane)
            {
                return false;
            }
            return HasLineCore(
                map,
                origin,
                target.Coord,
                target.Plane,
                options ?? HexLineQueryOptions.LineOfSight);
        }

        /// <summary>Line test to a coordinate that may not have a map cell. Same plane only.</summary>
        public static bool HasLineToCoordinate(
            HexMap map,
            int fromCellId,
            HexCoord targetCoord,
            int targetPlane,
            HexLineQueryOptions options = null)
        {
            ValidateMap(map);
            HexCell origin = map.GetCell(fromCellId);
            return HasLineCore(
                map,
                origin,
                targetCoord,
                targetPlane,
                options ?? HexLineQueryOptions.LineOfSight);
        }

        /// <summary>
        /// Filters an externally supplied raw region by line of sight. Input order is preserved
        /// and duplicates are removed. Candidates are assumed to be on the origin's plane.
        /// </summary>
        public static IReadOnlyList<HexCoord> FilterVisible(
            HexMap map,
            int fromCellId,
            IEnumerable<HexCoord> candidates,
            HexLineQueryOptions options = null)
        {
            ValidateMap(map);
            HexCell origin = map.GetCell(fromCellId);
            if (candidates == null)
            {
                throw new ArgumentNullException(nameof(candidates));
            }
            HexLineQueryOptions effective = options ?? HexLineQueryOptions.LineOfSight;
            var seen = new HashSet<HexCoord>();
            var result = new List<HexCoord>();
            foreach (HexCoord coord in candidates)
            {
                if (!seen.Add(coord))
                {
                    continue;
                }
                if (HasLineCore(map, origin, coord, origin.Plane, effective))
                {
                    result.Add(coord);
                }
            }
            return result.AsReadOnly();
        }

        /// <summary>
        /// Convenience wrapper for enemy/action attack ranges: uses the attack-range blocking
        /// preset and preserves the supplied raw shape. Unreachable cells may remain in the
        /// result; only blocking cells between origin and target are considered.
        /// </summary>
        public static IReadOnlyList<HexCoord> FilterAttackRange(
            HexMap map,
            int fromCellId,
            IEnumerable<HexCoord> rawAttackRange)
        {
            return FilterVisible(map, fromCellId, rawAttackRange, HexLineQueryOptions.AttackRange);
        }

        private static bool HasLineCore(
            HexMap map,
            HexCell origin,
            HexCoord targetCoord,
            int targetPlane,
            HexLineQueryOptions options)
        {
            if (origin.Plane != targetPlane)
            {
                return false;
            }

            IReadOnlyList<HexCoord> line = HexMath.GetLine(origin.Coord, targetCoord);
            for (int i = 1; i < line.Count; i++)
            {
                bool isTarget = i == line.Count - 1;
                if (isTarget && !options.IncludeTargetAsBlocker)
                {
                    continue;
                }
                HexCell cell;
                if (!map.TryGetCellAt(line[i], targetPlane, out cell))
                {
                    continue;
                }
                if (options.IsBlocking(cell))
                {
                    return false;
                }
            }
            return true;
        }

        private static void ValidateMap(HexMap map)
        {
            if (map == null)
            {
                throw new ArgumentNullException(nameof(map));
            }
        }
    }
}
