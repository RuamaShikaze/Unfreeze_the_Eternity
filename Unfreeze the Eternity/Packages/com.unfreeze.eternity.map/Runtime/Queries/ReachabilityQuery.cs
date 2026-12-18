using System;
using System.Collections.Generic;

namespace Unfreeze.Eternity.Map.Queries
{
    /// <summary>
    /// Cost-bounded reachability query. Budgets and movement rules are supplied by the caller;
    /// the map module does not infer an action's reach.
    /// </summary>
    public static class ReachabilityQuery
    {
        /// <summary>
        /// Finds cells whose cheapest path cost from the start is at most <paramref name="budget"/>.
        /// The start cell is always included. Other cells are included only when they satisfy
        /// <see cref="ITraversalRules.CanStopOnCell"/>. Cells that may be passed through but not
        /// stopped on are still traversed internally.
        /// </summary>
        public static ReachableResult GetReachable(
            HexMap map,
            int startCellId,
            int budget,
            ITraversalRules rules = null)
        {
            if (map == null)
            {
                throw new ArgumentNullException(nameof(map));
            }
            if (budget < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(budget), budget, "Budget must be non-negative.");
            }
            map.GetCell(startCellId);
            rules = rules ?? DefaultTraversalRules.Instance;

            TraversalSearchResult search = TraversalSearch.Run(map, startCellId, rules, budget, null);
            var included = new SortedDictionary<int, int>();
            foreach (KeyValuePair<int, int> reached in search.Costs)
            {
                if (reached.Key == startCellId || rules.CanStopOnCell(map, map.GetCell(reached.Key)))
                {
                    included.Add(reached.Key, reached.Value);
                }
            }
            return new ReachableResult(startCellId, budget, included);
        }
    }
}
