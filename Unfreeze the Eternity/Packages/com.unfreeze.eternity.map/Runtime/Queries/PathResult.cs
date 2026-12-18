using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Unfreeze.Eternity.Map.Queries
{
    /// <summary>Result of a cheapest-path query.</summary>
    public sealed class PathResult
    {
        internal PathResult(
            bool found,
            int startCellId,
            int targetCellId,
            int totalCost,
            List<int> cellIds,
            List<PathStep> steps)
        {
            Found = found;
            StartCellId = startCellId;
            TargetCellId = targetCellId;
            TotalCost = totalCost;
            CellIds = new ReadOnlyCollection<int>(cellIds ?? new List<int>());
            Steps = new ReadOnlyCollection<PathStep>(steps ?? new List<PathStep>());
        }

        public bool Found { get; }
        public int StartCellId { get; }
        public int TargetCellId { get; }
        public int TotalCost { get; }

        /// <summary>Cells in travel order, including start and target. Empty when not found.</summary>
        public IReadOnlyList<int> CellIds { get; }

        /// <summary>Edges in travel order. Empty when not found or start equals target.</summary>
        public IReadOnlyList<PathStep> Steps { get; }

        internal static PathResult NotFound(int startCellId, int targetCellId)
        {
            return new PathResult(false, startCellId, targetCellId, 0, null, null);
        }

        internal static PathResult Trivial(int startCellId)
        {
            return new PathResult(
                true,
                startCellId,
                startCellId,
                0,
                new List<int> { startCellId },
                new List<PathStep>());
        }
    }
}
