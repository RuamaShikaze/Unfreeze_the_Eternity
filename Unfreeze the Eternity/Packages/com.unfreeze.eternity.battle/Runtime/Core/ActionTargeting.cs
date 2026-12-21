using System;
using Unfreeze.Eternity.Map;
using Unfreeze.Eternity.Map.Queries;

namespace Unfreeze.Eternity.Battle
{
    public sealed class ResolvedActionTarget
    {
        public ResolvedActionTarget(int centerCellId, BattleUnit targetUnit)
        {
            CenterCellId = centerCellId;
            TargetUnit = targetUnit;
        }

        /// <summary>The chosen effect center (for Self, the actor's cell).</summary>
        public int CenterCellId { get; }

        /// <summary>The single enemy target, or null for Self / Cell targeting.</summary>
        public BattleUnit TargetUnit { get; }
    }

    /// <summary>
    /// Target validation shared by all actions. The action data supplies target mode and range;
    /// the map module supplies distance and line-of-attack blocking.
    /// </summary>
    public static class ActionTargeting
    {
        public static ResolvedActionTarget Resolve(BattleEngine engine, ActionDefinition definition, ActionPlayRequest request)
        {
            return Resolve(engine, definition, null, request);
        }

        public static ResolvedActionTarget Resolve(BattleEngine engine, ActionInstance card, ActionPlayRequest request)
        {
            if (card == null)
            {
                throw new ArgumentNullException(nameof(card));
            }
            return Resolve(engine, card.Definition, card, request);
        }

        private static ResolvedActionTarget Resolve(
            BattleEngine engine,
            ActionDefinition definition,
            ActionInstance card,
            ActionPlayRequest request)
        {
            if (engine == null)
            {
                throw new ArgumentNullException(nameof(engine));
            }
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }
            request = request ?? new ActionPlayRequest();

            BattleUnit actor = engine.Player;
            if (actor == null)
            {
                throw new BattleRuleException("No player unit exists.");
            }
            if (!actor.IsAlive)
            {
                throw new BattleRuleException("The player unit is not alive.");
            }

            switch (definition.TargetMode)
            {
                case TargetMode.Self:
                    return new ResolvedActionTarget(actor.CellId, null);

                case TargetMode.SingleEnemy:
                    if (!request.TargetUnitId.HasValue)
                    {
                        throw new BattleRuleException("Action '" + definition.Name + "' requires a single enemy target.");
                    }
                    BattleUnit target;
                    if (!engine.TryGetUnit(request.TargetUnitId.Value, out target))
                    {
                        throw new BattleRuleException("Target unit #" + request.TargetUnitId.Value + " does not exist.");
                    }
                    if (!target.IsAlive || target.Team != Team.Enemy)
                    {
                        throw new BattleRuleException("Target unit #" + target.Id + " is not a living enemy.");
                    }
                    EnsureCenterAllowed(
                        engine,
                        actor,
                        target.CellId,
                        ResolveRange(definition, card, engine, request),
                        definition.Name,
                        false);
                    return new ResolvedActionTarget(target.CellId, target);

                case TargetMode.Cell:
                    if (!request.TargetCellId.HasValue)
                    {
                        throw new BattleRuleException("Action '" + definition.Name + "' requires a target cell.");
                    }
                    HexCell targetCell;
                    if (!engine.Map.TryGetCell(request.TargetCellId.Value, out targetCell))
                    {
                        throw new BattleRuleException("Target cell #" + request.TargetCellId.Value + " does not exist.");
                    }
                    if (!targetCell.IsPlayable)
                    {
                        throw new BattleRuleException("Target cell #" + targetCell.Id + " is not a playable battle cell.");
                    }
                    EnsureCenterAllowed(
                        engine,
                        actor,
                        targetCell.Id,
                        ResolveRange(definition, card, engine, request),
                        definition.Name,
                        ActionEffectQueries.RequiresOpenTargetCell(definition));
                    return new ResolvedActionTarget(targetCell.Id, null);

                default:
                    throw new BattleRuleException("Unknown target mode " + definition.TargetMode + ".");
            }
        }

        private static int ResolveRange(
            ActionDefinition definition,
            ActionInstance card,
            BattleEngine engine,
            ActionPlayRequest request)
        {
            if (definition.RangeFormula != null)
            {
                if (card == null)
                {
                    throw new BattleRuleException(
                        "Action '" + definition.Name + "' uses a dynamic range and requires a card instance.");
                }
                return definition.ResolveRange(engine, card, request);
            }
            return definition.Range;
        }

        /// <summary>
        /// Returns true when <paramref name="centerCellId"/> can be chosen as the effect center
        /// from <paramref name="actor"/>. Terrain blocks via the map's attack-range line query.
        /// </summary>
        public static bool IsCenterSelectable(BattleEngine engine, BattleUnit actor, int centerCellId, int range)
        {
            return IsCenterSelectable(engine, actor, centerCellId, range, false);
        }

        public static bool IsCenterSelectable(
            BattleEngine engine,
            BattleUnit actor,
            int centerCellId,
            int range,
            bool requireOpenCell)
        {
            if (engine == null || actor == null || range < 0)
            {
                return false;
            }
            HexCell actorCell;
            HexCell centerCell;
            if (!engine.Map.TryGetCell(actor.CellId, out actorCell) ||
                !engine.Map.TryGetCell(centerCellId, out centerCell))
            {
                return false;
            }
            if (!centerCell.IsPlayable || actorCell.Plane != centerCell.Plane)
            {
                return false;
            }
            if (actorCell.Coord.DistanceTo(centerCell.Coord) > range)
            {
                return false;
            }
            if (requireOpenCell)
            {
                if (!centerCell.IsPassable)
                {
                    return false;
                }
                BattleUnit occupant = engine.Board.GetUnitAt(centerCell.Id);
                if (occupant != null && occupant.IsAlive)
                {
                    return false;
                }
            }
            if (actorCell.Id == centerCell.Id)
            {
                return true;
            }
            return LineOfSightQuery.HasLineOfAttack(engine.Map, actorCell.Id, centerCell.Id);
        }

        private static void EnsureCenterAllowed(
            BattleEngine engine,
            BattleUnit actor,
            int centerCellId,
            int range,
            string actionName,
            bool requireOpenCell)
        {
            if (!IsCenterSelectable(engine, actor, centerCellId, range, requireOpenCell))
            {
                HexCell center;
                string reason = "outside range or blocked by terrain";
                if (engine.Map.TryGetCell(centerCellId, out center))
                {
                    if (requireOpenCell && !center.IsPassable)
                    {
                        reason = "landing cell is not passable";
                    }
                    else if (requireOpenCell &&
                             engine.Board.GetUnitAt(center.Id) != null)
                    {
                        reason = "landing cell is occupied";
                    }
                    else
                    {
                        reason = "distance " + engine.Map.GetCell(actor.CellId).Coord.DistanceTo(center.Coord) +
                                 ", range " + range + ", or blocked by terrain";
                    }
                }
                throw new BattleRuleException("Action '" + actionName + "' cannot choose cell #" + centerCellId + " as its center (" + reason + ").");
            }
        }
    }
}
