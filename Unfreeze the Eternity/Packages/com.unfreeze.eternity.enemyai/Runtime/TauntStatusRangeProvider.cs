using System;
using Unfreeze.Eternity.Battle;

namespace Unfreeze.Eternity.EnemyAI
{
    /// <summary>
    /// Reads the taunt radius stored in the taunt status stacks (the summon primitive writes
    /// its taunt radius there). Hosts that use EnemyAiPlanner can pass this as the optional
    /// <see cref="IEnemyTauntRangeProvider"/>.
    /// </summary>
    public sealed class TauntStatusRangeProvider : IEnemyTauntRangeProvider
    {
        public const string DefaultStatusId = "taunt";

        public TauntStatusRangeProvider(string statusId = DefaultStatusId)
        {
            if (string.IsNullOrWhiteSpace(statusId))
            {
                throw new ArgumentException("Taunt status id must be non-empty.", nameof(statusId));
            }
            StatusId = statusId;
        }

        public string StatusId { get; }

        public bool TryGetTauntRadius(BattleUnit taunter, out int radiusHex)
        {
            radiusHex = 0;
            if (taunter == null || !taunter.HasStatus(StatusId))
            {
                return false;
            }
            int stacks = taunter.GetStatusStacks(StatusId);
            if (stacks <= 0)
            {
                return false;
            }
            radiusHex = stacks;
            return true;
        }
    }
}
