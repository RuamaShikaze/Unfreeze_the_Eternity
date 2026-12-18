using System;
using System.Collections.Generic;

namespace Unfreeze.Eternity.Map.Queries
{
    internal readonly struct TraversalPredecessor
    {
        public int FromCellId { get; }
        public int? LinkId { get; }
        public int StepCost { get; }

        public TraversalPredecessor(int fromCellId, int? linkId, int stepCost)
        {
            FromCellId = fromCellId;
            LinkId = linkId;
            StepCost = stepCost;
        }
    }

    internal sealed class TraversalSearchResult
    {
        public Dictionary<int, int> Costs { get; }
        public Dictionary<int, TraversalPredecessor> Predecessors { get; }

        public TraversalSearchResult(
            Dictionary<int, int> costs,
            Dictionary<int, TraversalPredecessor> predecessors)
        {
            Costs = costs;
            Predecessors = predecessors;
        }
    }

    /// <summary>
    /// Shared deterministic Dijkstra engine. Ties are broken by lower cell id.
    /// </summary>
    internal static class TraversalSearch
    {
        public static TraversalSearchResult Run(
            HexMap map,
            int startCellId,
            ITraversalRules rules,
            int maxCost,
            int? stopAtCellId)
        {
            if (map == null)
            {
                throw new ArgumentNullException(nameof(map));
            }
            if (rules == null)
            {
                throw new ArgumentNullException(nameof(rules));
            }
            if (maxCost < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxCost), maxCost, "Maximum cost must be non-negative.");
            }
            map.GetCell(startCellId);

            var costs = new Dictionary<int, int>();
            var predecessors = new Dictionary<int, TraversalPredecessor>();
            var open = new SortedSet<(int Cost, int CellId)>();
            costs[startCellId] = 0;
            open.Add((0, startCellId));

            while (open.Count > 0)
            {
                (int Cost, int CellId) entry = open.Min;
                open.Remove(entry);

                int currentCost;
                if (!costs.TryGetValue(entry.CellId, out currentCost) || currentCost != entry.Cost)
                {
                    continue;
                }
                if (stopAtCellId.HasValue && entry.CellId == stopAtCellId.Value)
                {
                    break;
                }

                IReadOnlyList<MapEdge> edges = MapTopologyQuery.GetOutgoingEdges(map, entry.CellId);
                for (int i = 0; i < edges.Count; i++)
                {
                    MapEdge edge = edges[i];
                    HexCell destination = map.GetCell(edge.ToCellId);
                    int stepCost;
                    if (edge.LinkId.HasValue)
                    {
                        MapLink link = map.GetLink(edge.LinkId.Value);
                        if (!rules.CanUseLink(map, link, entry.CellId))
                        {
                            continue;
                        }
                        if (!rules.CanEnterCell(map, destination))
                        {
                            continue;
                        }
                        stepCost = RequireNonNegativeCost(
                            rules.GetLinkCost(map, link, entry.CellId),
                            "link #" + link.Id);
                    }
                    else
                    {
                        if (!rules.CanEnterCell(map, destination))
                        {
                            continue;
                        }
                        stepCost = RequireNonNegativeCost(
                            rules.GetEnterCost(map, destination),
                            "cell #" + destination.Id);
                    }

                    long candidateLong = (long)entry.Cost + stepCost;
                    if (candidateLong > maxCost || candidateLong > int.MaxValue)
                    {
                        continue;
                    }
                    int candidateCost = (int)candidateLong;
                    int knownCost;
                    if (costs.TryGetValue(edge.ToCellId, out knownCost) && candidateCost >= knownCost)
                    {
                        continue;
                    }

                    costs[edge.ToCellId] = candidateCost;
                    predecessors[edge.ToCellId] = new TraversalPredecessor(
                        entry.CellId,
                        edge.LinkId,
                        stepCost);
                    open.Add((candidateCost, edge.ToCellId));
                }
            }

            return new TraversalSearchResult(costs, predecessors);
        }

        private static int RequireNonNegativeCost(int cost, string source)
        {
            if (cost < 0)
            {
                throw new InvalidOperationException(
                    "Traversal rules returned a negative cost (" + cost + ") for " + source + ".");
            }
            return cost;
        }
    }
}
