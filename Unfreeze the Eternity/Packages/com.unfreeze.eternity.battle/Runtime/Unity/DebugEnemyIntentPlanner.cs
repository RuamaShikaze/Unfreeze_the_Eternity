using System.Collections.Generic;
using Unfreeze.Eternity.Battle;
using Unfreeze.Eternity.Map;
using Unfreeze.Eternity.Map.Queries;
using Unfreeze.Eternity.Map.Regions;

namespace Unfreeze.Eternity.Battle.Unity
{
    /// <summary>
    /// Debug-only intent planner. It demonstrates the intended split: the core executes any
    /// locked intent (move, attack, or move-then-attack); the planner decides what to lock.
    /// If the player is outside the attack region, it looks for a reachable cell that brings the
    /// player into range, preferring the closest one; otherwise it simply advances. Real enemy
    /// behavior must be designed by the enemy/AI content session; this is not a gameplay AI.
    /// </summary>
    public sealed class DebugEnemyIntentPlanner : IEnemyIntentPlanner
    {
        private readonly RegionDefinition _attackRegion;
        private readonly int _moveBudget;

        public DebugEnemyIntentPlanner(RegionDefinition attackRegion, int moveBudget)
        {
            _attackRegion = attackRegion;
            _moveBudget = moveBudget < 0 ? 0 : moveBudget;
        }

        public EnemyIntent PlanIntent(BattleEngine engine, BattleUnit enemy)
        {
            if (engine == null || enemy == null || engine.Player == null || !engine.Player.IsAlive)
            {
                return null;
            }
            if (IsPlayerInAttackRange(engine, enemy.CellId, engine.Player))
            {
                return new EnemyIntent("attack", new EnemyAttackStep(_attackRegion));
            }

            var rules = new BattleTraversalRules(engine.Board, enemy, MovementTraits.None);
            ReachableResult reachable = ReachabilityQuery.GetReachable(engine.Map, enemy.CellId, _moveBudget, rules);
            HexCell playerCell = engine.Map.GetCell(engine.Player.CellId);
            int bestCellId = 0;
            int bestDistance = int.MaxValue;
            bool bestCanAttack = false;
            for (int i = 0; i < reachable.CellIds.Count; i++)
            {
                int cellId = reachable.CellIds[i];
                if (cellId == enemy.CellId)
                {
                    continue;
                }
                HexCell candidate = engine.Map.GetCell(cellId);
                if (candidate.Plane != playerCell.Plane)
                {
                    continue;
                }
                bool canAttack = IsPlayerInAttackRange(engine, cellId, engine.Player);
                int distance = candidate.Coord.DistanceTo(playerCell.Coord);
                if (bestCellId == 0 ||
                    (canAttack && !bestCanAttack) ||
                    (canAttack == bestCanAttack && distance < bestDistance))
                {
                    bestCellId = cellId;
                    bestDistance = distance;
                    bestCanAttack = canAttack;
                }
            }

            if (bestCellId == 0)
            {
                return null;
            }
            if (bestCanAttack)
            {
                return new EnemyIntent("advance-attack",
                    new EnemyMoveStep(bestCellId),
                    new EnemyAttackStep(_attackRegion));
            }
            return new EnemyIntent("advance", new EnemyMoveStep(bestCellId));
        }

        private bool IsPlayerInAttackRange(BattleEngine engine, int anchorCellId, BattleUnit player)
        {
            RegionPlacementResult placement = RegionPlacementQuery.Resolve(engine.Map, _attackRegion, anchorCellId);
            IReadOnlyList<RegionPlacement> cells = placement.EffectiveCells;
            for (int i = 0; i < cells.Count; i++)
            {
                if (cells[i].MapCellId == player.CellId)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
