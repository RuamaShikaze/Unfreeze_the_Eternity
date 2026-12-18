using System;

namespace Unfreeze.Eternity.Map.Queries
{
    /// <summary>
    /// Blocking rule for line queries. The default line-of-sight and attack-range presets read
    /// the standard cell properties; any other predicate can be supplied for dynamic smoke,
    /// special walls, or future properties.
    /// </summary>
    public sealed class HexLineQueryOptions
    {
        private readonly Func<HexCell, bool> _isBlocking;

        public HexLineQueryOptions(Func<HexCell, bool> isBlocking, bool includeTargetAsBlocker = false)
        {
            if (isBlocking == null)
            {
                throw new ArgumentNullException(nameof(isBlocking));
            }
            _isBlocking = isBlocking;
            IncludeTargetAsBlocker = includeTargetAsBlocker;
        }

        public static HexLineQueryOptions LineOfSight { get; } =
            new HexLineQueryOptions(cell => cell.BlocksLineOfSight);

        public static HexLineQueryOptions AttackRange { get; } =
            new HexLineQueryOptions(cell => cell.BlocksAttackRange);

        /// <summary>
        /// By default the target cell itself may be an obstacle and is still considered
        /// reachable. Set true when the target cell's own property should block the line.
        /// </summary>
        public bool IncludeTargetAsBlocker { get; }

        public bool IsBlocking(HexCell cell)
        {
            return _isBlocking(cell);
        }

        /// <summary>Creates a predicate reading an arbitrary boolean cell property.</summary>
        public static HexLineQueryOptions FromProperty(
            PropertyKey key,
            bool fallback = false,
            bool includeTargetAsBlocker = false)
        {
            return new HexLineQueryOptions(
                cell => cell.Properties.GetBoolean(key, fallback),
                includeTargetAsBlocker);
        }
    }
}
