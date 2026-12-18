using System;
using System.Collections.Generic;

namespace Unfreeze.Eternity.Map.Queries
{
    /// <summary>
    /// Cheapest-path query using caller-supplied costs/rules. The query does not know about
    /// actions, turn budgets or map generation; those values come from the calling module.
    /// </summary>
    public static class PathfindingQuery
    {
        /// <summary>
        /// Finds the cheapest path from start to target. Start and target may be the same cell,
        /// in which case a trivial path is returned. Otherwise the target must satisfy
        /// <see cref="ITraversalRules.CanStopOnCell"/>.
        /// </summary>
        public static PathResult FindPath(
            HexMap map,
            int startCellId,
            int targetCellId,
            ITraversalRules rules = null)
        {
            if (map == null)
            {
                throw new ArgumentNullException(nameof(map));
            }
            map.GetCell(startCellId);
            HexCell targetCell = map.GetCell(targetCellId);
            rules = rules ?? DefaultTraversalRules.Instance;

            if (startCellId == targetCellId)
            {
                return PathResult.Trivial(startCellId);
            }
            if (!rules.CanStopOnCell(map, targetCell))
            {
                return PathResult.NotFound(startCellId, targetCellId);
            }

            TraversalSearchResult search = TraversalSearch.Run(
                map,
                startCellId,
                rules,
                int.MaxValue,
                targetCellId);
            int totalCost;
            if (!search.Costs.TryGetValue(targetCellId, out totalCost))
            {
                return PathResult.NotFound(startCellId, targetCellId);
            }

            var reversedCells = new List<int>();
            var reversedSteps = new List<PathStep>();
            int current = targetCellId;
            while (current != startCellId)
            {
                reversedCells.Add(current);
                TraversalPredecessor predecessor;
                if (!search.Predecessors.TryGetValue(current, out predecessor))
                {
                    // Defensive: should be impossible when the target has a cost.
                    return PathResult.NotFound(startCellId, targetCellId);
                }
                reversedSteps.Add(new PathStep(
                    predecessor.FromCellId,
                    current,
                    predecessor.LinkId,
                    predecessor.StepCost));
                current = predecessor.FromCellId;
            }
            reversedCells.Add(startCellId);
            reversedCells.Reverse();
            reversedSteps.Reverse();
            return new PathResult(
                true,
                startCellId,
                targetCellId,
                totalCost,
                reversedCells,
                reversedSteps);
        }
    }
}
