using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Unfreeze.Eternity.Map.Queries
{
    /// <summary>
    /// Cells reachable from a start cell within a cost budget. Only valid stop cells are
    /// listed (plus the start cell itself). Costs are the cheapest path costs found.
    /// </summary>
    public sealed class ReachableResult
    {
        internal ReachableResult(int startCellId, int budget, SortedDictionary<int, int> costs)
        {
            StartCellId = startCellId;
            Budget = budget;
            CostByCell = new ReadOnlyDictionary<int, int>(costs);

            var ids = new List<int>(costs.Keys);
            ids.Sort((a, b) =>
            {
                int costCompare = costs[a].CompareTo(costs[b]);
                return costCompare != 0 ? costCompare : a.CompareTo(b);
            });
            CellIds = new ReadOnlyCollection<int>(ids);
        }

        public int StartCellId { get; }
        public int Budget { get; }

        /// <summary>Cheapest cost for every listed cell, keyed by cell id.</summary>
        public IReadOnlyDictionary<int, int> CostByCell { get; }

        /// <summary>Listed cell ids ordered by cost, then id.</summary>
        public IReadOnlyList<int> CellIds { get; }

        public bool Contains(int cellId)
        {
            return CostByCell.ContainsKey(cellId);
        }

        public bool TryGetCost(int cellId, out int cost)
        {
            return CostByCell.TryGetValue(cellId, out cost);
        }
    }
}
