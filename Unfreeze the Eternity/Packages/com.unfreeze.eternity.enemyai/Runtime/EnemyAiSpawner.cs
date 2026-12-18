using System;
using Unfreeze.Eternity.Battle;

namespace Unfreeze.Eternity.EnemyAI
{
    /// <summary>
    /// Convenience spawner: creates the BattleUnit from an EnemyDefinition, always with zero
    /// initial shield, and binds it to the planner. Use this instead of AddEnemy when a
    /// definition has movement traits.
    /// </summary>
    public static class EnemyAiSpawner
    {
        public static BattleUnit Spawn(
            BattleEngine engine,
            EnemyAiPlanner planner,
            string enemyId,
            int cellId)
        {
            if (engine == null)
            {
                throw new ArgumentNullException(nameof(engine));
            }
            if (planner == null)
            {
                throw new ArgumentNullException(nameof(planner));
            }
            EnemyDefinition definition;
            if (!planner.Catalog.TryGetEnemy(enemyId, out definition))
            {
                throw new ArgumentException("Unknown enemy id '" + enemyId + "'.", nameof(enemyId));
            }
            BattleUnit unit = engine.AddUnit(
                definition.Name,
                Team.Enemy,
                UnitKind.Enemy,
                definition.MaxHp,
                0,
                definition.Speed,
                cellId,
                definition.MovementTraits);
            planner.BindEnemy(engine, unit, enemyId);
            return unit;
        }
    }
}
