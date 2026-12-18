using System.Collections.Generic;
using Unfreeze.Eternity.Map;
using Unfreeze.Eternity.Map.Queries;

namespace MapCore.Tests
{
    internal sealed class TestTraversalRules : ITraversalRules
    {
        public readonly HashSet<int> BlockedCells = new HashSet<int>();
        public readonly HashSet<int> NonStoppableCells = new HashSet<int>();
        public readonly Dictionary<int, int> CellCostOverrides = new Dictionary<int, int>();
        public readonly HashSet<int> BlockedLinks = new HashSet<int>();
        public readonly Dictionary<int, int> LinkCostOverrides = new Dictionary<int, int>();
        public bool AllowStop = true;

        public bool CanEnterCell(HexMap map, HexCell cell)
        {
            return cell.IsPlayable && cell.IsPassable && !BlockedCells.Contains(cell.Id);
        }

        public bool CanStopOnCell(HexMap map, HexCell cell)
        {
            return AllowStop && CanEnterCell(map, cell) && !NonStoppableCells.Contains(cell.Id);
        }

        public int GetEnterCost(HexMap map, HexCell cell)
        {
            int cost;
            return CellCostOverrides.TryGetValue(cell.Id, out cost) ? cost : cell.MoveCost;
        }

        public bool CanUseLink(HexMap map, MapLink link, int fromCellId)
        {
            return !BlockedLinks.Contains(link.Id);
        }

        public int GetLinkCost(HexMap map, MapLink link, int fromCellId)
        {
            int cost;
            return LinkCostOverrides.TryGetValue(link.Id, out cost) ? cost : link.Cost;
        }
    }
}
