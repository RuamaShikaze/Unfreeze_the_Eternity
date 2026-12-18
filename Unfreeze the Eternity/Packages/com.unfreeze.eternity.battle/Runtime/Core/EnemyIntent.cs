using System;
using System.Collections.Generic;
using Unfreeze.Eternity.Map.Regions;

namespace Unfreeze.Eternity.Battle
{
    /// <summary>A locked enemy plan: ordered steps executed during the enemy phase.</summary>
    public sealed class EnemyIntent
    {
        public EnemyIntent(string name, params IEnemyIntentStep[] steps)
            : this(name, (IEnumerable<IEnemyIntentStep>)steps)
        {
        }

        public EnemyIntent(string name, IEnumerable<IEnemyIntentStep> steps)
        {
            if (steps == null)
            {
                throw new ArgumentNullException(nameof(steps));
            }
            Name = name ?? string.Empty;
            var list = new List<IEnemyIntentStep>();
            foreach (IEnemyIntentStep step in steps)
            {
                if (step == null)
                {
                    throw new ArgumentException("Intent steps must not be null.", nameof(steps));
                }
                list.Add(step);
            }
            Steps = list.AsReadOnly();
        }

        public string Name { get; }

        public IReadOnlyList<IEnemyIntentStep> Steps { get; }

        public bool IsEmpty
        {
            get { return Steps.Count == 0; }
        }
    }

    public interface IEnemyIntentStep
    {
        void Execute(BattleEngine engine, BattleUnit enemy);
    }

    /// <summary>
    /// AI / content hook. The engine calls this for every living enemy when a player turn
    /// starts (after start-of-turn effects and the opening draw), then keeps the returned intent
    /// locked until the enemy phase. Whether to move because the player is out of range is
    /// decided here, not in the core.
    /// </summary>
    public interface IEnemyIntentPlanner
    {
        EnemyIntent PlanIntent(BattleEngine engine, BattleUnit enemy);
    }

    /// <summary>
    /// Moves the enemy to a destination cell. The engine computes/validates the path with the
    /// map package and the unit's movement traits; no movement-point budget is imposed here.
    /// </summary>
    public sealed class EnemyMoveStep : IEnemyIntentStep
    {
        public EnemyMoveStep(int destinationCellId)
        {
            if (destinationCellId <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(destinationCellId), destinationCellId, "Destination cell id must be positive.");
            }
            DestinationCellId = destinationCellId;
        }

        public int DestinationCellId { get; }

        public void Execute(BattleEngine engine, BattleUnit enemy)
        {
            engine.ExecuteEnemyMove(enemy, DestinationCellId);
        }
    }

    /// <summary>
    /// Executes one enemy attack: place the region template at the enemy's current cell, then
    /// for every effective cell and every chronological value in that cell apply one damage
    /// segment to the unit currently standing there. The region's obstacle filter is honored.
    /// </summary>
    public sealed class EnemyAttackStep : IEnemyIntentStep
    {
        public EnemyAttackStep(RegionDefinition region, DamageType damageType = DamageType.Normal)
        {
            Region = region ?? throw new ArgumentNullException(nameof(region));
            DamageType = damageType;
        }

        public RegionDefinition Region { get; }

        public DamageType DamageType { get; }

        public void Execute(BattleEngine engine, BattleUnit enemy)
        {
            engine.ExecuteEnemyAttackStep(enemy, Region, DamageType);
        }
    }
}
