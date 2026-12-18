using System;
using System.Collections.Generic;

namespace Unfreeze.Eternity.Map.Queries
{
    /// <summary>
    /// Structural adjacency derived from coordinates + plane, plus explicit special links.
    /// No traversal rules are applied here; this is the raw topology layer.
    /// </summary>
    public static class MapTopologyQuery
    {
        /// <summary>
        /// Ordinary same-plane neighbours that actually exist. Ordered by
        /// <see cref="HexDirection"/>: East, SouthEast, SouthWest, West, NorthWest, NorthEast.
        /// </summary>
        public static IReadOnlyList<HexCell> GetNeighborCells(HexMap map, int cellId)
        {
            ValidateMap(map);
            HexCell cell = map.GetCell(cellId);
            var result = new List<HexCell>(6);
            for (int i = 0; i < 6; i++)
            {
                HexCoord coord = cell.Coord.Neighbor((HexDirection)i);
                HexCell neighbor;
                if (map.TryGetCellAt(coord, cell.Plane, out neighbor))
                {
                    result.Add(neighbor);
                }
            }
            return result;
        }

        /// <summary>
        /// All outgoing structural edges from a cell: ordinary neighbours first (direction
        /// order), then outgoing special links ordered by link id.
        /// </summary>
        public static IReadOnlyList<MapEdge> GetOutgoingEdges(HexMap map, int cellId)
        {
            ValidateMap(map);
            HexCell cell = map.GetCell(cellId);
            var result = new List<MapEdge>(6);
            for (int i = 0; i < 6; i++)
            {
                HexCoord coord = cell.Coord.Neighbor((HexDirection)i);
                HexCell neighbor;
                if (map.TryGetCellAt(coord, cell.Plane, out neighbor))
                {
                    result.Add(new MapEdge(cellId, neighbor.Id, null));
                }
            }

            IReadOnlyList<MapLink> outgoingLinks = map.GetOutgoingLinks(cellId);
            for (int i = 0; i < outgoingLinks.Count; i++)
            {
                MapLink link = outgoingLinks[i];
                result.Add(new MapEdge(cellId, link.GetOtherCellId(cellId), link.Id));
            }
            return result;
        }

        /// <summary>
        /// Distinct adjacent cell ids, sorted ascending. Ordinary adjacency and optional
        /// outgoing links are included. Direction and passability are ignored.
        /// </summary>
        public static IReadOnlyList<int> GetAdjacentCellIds(HexMap map, int cellId, bool includeLinks = true)
        {
            ValidateMap(map);
            HexCell cell = map.GetCell(cellId);
            var ids = new SortedSet<int>();
            for (int i = 0; i < 6; i++)
            {
                HexCell neighbor;
                if (map.TryGetCellAt(cell.Coord.Neighbor((HexDirection)i), cell.Plane, out neighbor))
                {
                    ids.Add(neighbor.Id);
                }
            }
            if (includeLinks)
            {
                IReadOnlyList<MapLink> outgoingLinks = map.GetOutgoingLinks(cellId);
                for (int i = 0; i < outgoingLinks.Count; i++)
                {
                    ids.Add(outgoingLinks[i].GetOtherCellId(cellId));
                }
            }
            return new List<int>(ids);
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
