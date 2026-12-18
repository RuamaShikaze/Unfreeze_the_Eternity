using System;
using System.Collections.Generic;

namespace Unfreeze.Eternity.Map.Queries
{
    /// <summary>
    /// Radius/region queries over map cells. Radius values and raw region coordinates are
    /// supplied by the caller (for example an action or enemy-intent module); these helpers
    /// resolve them against existing playable cells and return deterministic ordering.
    /// They deliberately do not filter by passability, so attack overlays can still cover
    /// cells that are temporarily or permanently non-traversable. Display-only
    /// (playable=false) cells are excluded unless explicitly requested.
    /// </summary>
    public static class RangeQuery
    {
        /// <summary>Existing cells on the center's plane within an inclusive hex radius.</summary>
        public static IReadOnlyList<HexCell> GetCellsInRadius(
            HexMap map,
            int centerCellId,
            int radius,
            bool includeNonPlayable = false)
        {
            ValidateMap(map);
            HexCell center = map.GetCell(centerCellId);
            IReadOnlyList<HexCoord> coords = HexMath.GetDisk(center.Coord, radius);
            var cells = Resolve(map, center.Plane, coords, includeNonPlayable);
            cells.Sort((a, b) =>
            {
                int distanceCompare = a.Coord.DistanceTo(center.Coord).CompareTo(b.Coord.DistanceTo(center.Coord));
                if (distanceCompare != 0) return distanceCompare;
                int qCompare = a.Coord.Q.CompareTo(b.Coord.Q);
                return qCompare != 0 ? qCompare : a.Coord.R.CompareTo(b.Coord.R);
            });
            return cells.AsReadOnly();
        }

        /// <summary>Existing cells on the center's plane exactly at the given radius.</summary>
        public static IReadOnlyList<HexCell> GetCellsInRing(
            HexMap map,
            int centerCellId,
            int radius,
            bool includeNonPlayable = false)
        {
            ValidateMap(map);
            HexCell center = map.GetCell(centerCellId);
            IReadOnlyList<HexCoord> coords = HexMath.GetRing(center.Coord, radius);
            var cells = Resolve(map, center.Plane, coords, includeNonPlayable);
            cells.Sort((a, b) =>
            {
                int qCompare = a.Coord.Q.CompareTo(b.Coord.Q);
                return qCompare != 0 ? qCompare : a.Coord.R.CompareTo(b.Coord.R);
            });
            return cells.AsReadOnly();
        }

        /// <summary>
        /// Existing cells at the supplied coordinates on one plane. Missing cells are skipped.
        /// Result is ordered by Q then R; duplicate coordinates are ignored.
        /// </summary>
        public static IReadOnlyList<HexCell> GetCellsInRegion(
            HexMap map,
            int plane,
            IEnumerable<HexCoord> coordinates,
            bool includeNonPlayable = false)
        {
            ValidateMap(map);
            if (coordinates == null)
            {
                throw new ArgumentNullException(nameof(coordinates));
            }
            var sortedCoords = new SortedSet<HexCoord>();
            foreach (HexCoord coord in coordinates)
            {
                sortedCoords.Add(coord);
            }
            var cells = new List<HexCell>(sortedCoords.Count);
            foreach (HexCoord coord in sortedCoords)
            {
                HexCell cell;
                if (map.TryGetCellAt(coord, plane, out cell) && (includeNonPlayable || cell.IsPlayable))
                {
                    cells.Add(cell);
                }
            }
            return cells.AsReadOnly();
        }

        private static List<HexCell> Resolve(
            HexMap map,
            int plane,
            IReadOnlyList<HexCoord> coords,
            bool includeNonPlayable)
        {
            var cells = new List<HexCell>(coords.Count);
            for (int i = 0; i < coords.Count; i++)
            {
                HexCell cell;
                if (map.TryGetCellAt(coords[i], plane, out cell) &&
                    (includeNonPlayable || cell.IsPlayable))
                {
                    cells.Add(cell);
                }
            }
            return cells;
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
