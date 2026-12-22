using System;
using System.Collections.Generic;
using Unfreeze.Eternity.Map;
using Unfreeze.Eternity.Map.Queries;
using Unfreeze.Eternity.Map.Regions;

namespace Unfreeze.Eternity.Battle
{
    public sealed class DiscardSelectedHandCardsParameters : EffectParameters
    {
        public DiscardSelectedHandCardsParameters(
            int minimumCount,
            int maximumCount = -1,
            string countVariable = null)
        {
            if (minimumCount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(minimumCount), minimumCount, "minimumCount must be non-negative.");
            }
            if (maximumCount < -1)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumCount), maximumCount, "maximumCount must be -1 or non-negative.");
            }
            if (maximumCount >= 0 && maximumCount < minimumCount)
            {
                throw new ArgumentException("maximumCount must be at least minimumCount.", nameof(maximumCount));
            }
            EffectValueRules.RequireValidVariableName(countVariable, nameof(countVariable));
            MinimumCount = minimumCount;
            MaximumCount = maximumCount;
            CountVariable = countVariable;
        }

        public int MinimumCount { get; }

        public int MaximumCount { get; }

        public string CountVariable { get; }
    }

    internal sealed class DiscardSelectedHandCardsEffect :
        EffectDefinition<DiscardSelectedHandCardsParameters>,
        IHandSelectionEffect
    {
        public override string Id
        {
            get { return EffectIds.DiscardSelectedHandCards; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.DiscardSelectedHandCards; }
        }

        public ActionHandSelectionRequirement GetHandSelectionRequirement(EffectParameters parameters)
        {
            DiscardSelectedHandCardsParameters typed = parameters as DiscardSelectedHandCardsParameters;
            if (typed == null)
            {
                throw new ArgumentException("Expected DiscardSelectedHandCardsParameters.", nameof(parameters));
            }
            return new ActionHandSelectionRequirement(true, typed.MinimumCount, typed.MaximumCount);
        }

        protected override void Execute(EffectContext context, DiscardSelectedHandCardsParameters parameters)
        {
            List<int> selectedIds = context.Request.SelectedCardIds;
            var selected = new List<ActionInstance>();
            if (selectedIds != null)
            {
                var seen = new HashSet<int>();
                for (int i = 0; i < selectedIds.Count; i++)
                {
                    int id = selectedIds[i];
                    if (!seen.Add(id))
                    {
                        continue;
                    }
                    ActionInstance card;
                    if (!context.Engine.Cards.TryGetCard(id, out card) ||
                        card == null ||
                        card.Zone != CardZone.Hand)
                    {
                        throw new BattleRuleException("Selected card #" + id + " is not a hand card.");
                    }
                    selected.Add(card);
                }
            }
            if (selected.Count < parameters.MinimumCount ||
                (parameters.MaximumCount >= 0 && selected.Count > parameters.MaximumCount))
            {
                throw new BattleRuleException(
                    "Discard selection count is invalid: expected " + parameters.MinimumCount +
                    ".." + parameters.MaximumCount + ", got " + selected.Count + ".");
            }
            for (int i = 0; i < selected.Count; i++)
            {
                context.Engine.Cards.Discard(selected[i]);
            }
            if (!string.IsNullOrEmpty(parameters.CountVariable))
            {
                context.SetVariable(parameters.CountVariable, selected.Count);
            }
        }
    }

    public sealed class DiscardDeferredHandCardParameters : EffectParameters
    {
        public DiscardDeferredHandCardParameters(int count = 1)
        {
            if (count <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(count), count, "count must be positive.");
            }
            Count = count;
        }

        public int Count { get; }
    }

    internal sealed class DiscardDeferredHandCardEffect : EffectDefinition<DiscardDeferredHandCardParameters>
    {
        public override string Id
        {
            get { return EffectIds.DiscardDeferredHandCard; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.DiscardDeferredHandCard; }
        }

        protected override void Execute(EffectContext context, DiscardDeferredHandCardParameters parameters)
        {
            context.Engine.RequestPendingDiscard(parameters.Count, context.Action);
        }
    }

    public sealed class MoveAwayFromTargetParameters : EffectParameters
    {
        public MoveAwayFromTargetParameters(int maxSteps)
        {
            if (maxSteps < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxSteps), maxSteps, "maxSteps must be non-negative.");
            }
            MaxSteps = maxSteps;
        }

        public int MaxSteps { get; }
    }

    internal sealed class MoveAwayFromTargetEffect : EffectDefinition<MoveAwayFromTargetParameters>
    {
        public override string Id
        {
            get { return EffectIds.MoveAwayFromTarget; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.MoveAwayFromTarget; }
        }

        protected override void Execute(EffectContext context, MoveAwayFromTargetParameters parameters)
        {
            if (context.Actor == null || !context.Actor.IsAlive || context.TargetUnit == null ||
                parameters.MaxSteps <= 0)
            {
                return;
            }
            HexCell actorCell;
            HexCell targetCell;
            if (!context.Engine.Map.TryGetCell(context.Actor.CellId, out actorCell) ||
                !context.Engine.Map.TryGetCell(context.TargetUnit.CellId, out targetCell) ||
                actorCell.Plane != targetCell.Plane ||
                actorCell.Coord.DistanceTo(targetCell.Coord) != 1)
            {
                return;
            }

            HexDirection awayDirection = HexDirection.East;
            bool found = false;
            IReadOnlyList<HexDirection> directions = HexMath.Directions;
            for (int i = 0; i < directions.Count; i++)
            {
                if (targetCell.Coord.Neighbor(directions[i]) == actorCell.Coord)
                {
                    awayDirection = directions[i];
                    found = true;
                    break;
                }
            }
            if (!found)
            {
                return;
            }

            int maxSteps = context.Engine.GetMovementStepLimit(parameters.MaxSteps);
            var path = new List<int>();
            HexCoord cursor = actorCell.Coord;
            for (int i = 0; i < maxSteps; i++)
            {
                cursor = cursor.Neighbor(awayDirection);
                HexCell cell;
                if (!context.Engine.Map.TryGetCellAt(cursor, actorCell.Plane, out cell))
                {
                    break;
                }
                path.Add(cell.Id);
            }
            if (path.Count == 0)
            {
                return;
            }
            int consumed;
            context.Engine.MoveUnitAlongPath(
                context.Actor,
                path,
                0,
                maxSteps,
                context.Definition.MovementTraits,
                out consumed);
        }
    }

    public sealed class ScheduleSecondaryCardParameters : EffectParameters
    {
        public ScheduleSecondaryCardParameters(string generatedActionId, int count = 1)
        {
            if (string.IsNullOrWhiteSpace(generatedActionId))
            {
                throw new ArgumentException("Generated action id must be non-empty.", nameof(generatedActionId));
            }
            if (count <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(count), count, "count must be positive.");
            }
            GeneratedActionId = generatedActionId;
            Count = count;
        }

        public string GeneratedActionId { get; }

        public int Count { get; }
    }

    internal sealed class ScheduleSecondaryCardEffect : EffectDefinition<ScheduleSecondaryCardParameters>
    {
        public override string Id
        {
            get { return EffectIds.ScheduleSecondaryCard; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.ScheduleSecondaryCard; }
        }

        protected override void ValidateRuntime(BattleEngine engine, ScheduleSecondaryCardParameters parameters)
        {
            engine.ResolveActionDefinition(parameters.GeneratedActionId);
        }

        protected override void Execute(EffectContext context, ScheduleSecondaryCardParameters parameters)
        {
            ActionDefinition generated = context.Engine.ResolveActionDefinition(parameters.GeneratedActionId);
            int recordedCell = context.ActorOriginCellId;
            BattleTrigger scheduled = null;
            scheduled = context.Engine.Triggers.Add(
                TriggerType.TurnStarted,
                TriggerLifetime.Battle,
                delegate(BattleTriggerContext triggerContext)
                {
                    if (scheduled != null)
                    {
                        context.Engine.Triggers.Remove(scheduled);
                    }
                    for (int i = 0; i < parameters.Count; i++)
                    {
                        ActionInstance card = context.Engine.Cards.CreateCard(generated);
                        card.RecordedCellId = recordedCell;
                        context.Engine.Cards.PlaceCard(card, CardZone.Hand, true);
                    }
                },
                context.Action,
                context.Actor,
                -1,
                null,
                context.Action.Definition.Id);
        }
    }

    internal sealed class TeleportRecordedEffect : EffectDefinition<EmptyEffectParameters>
    {
        public override string Id
        {
            get { return EffectIds.TeleportRecorded; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.TeleportRecorded; }
        }

        protected override void Execute(EffectContext context, EmptyEffectParameters parameters)
        {
            if (context.Actor == null || !context.Actor.IsAlive ||
                !context.Action.RecordedCellId.HasValue)
            {
                return;
            }
            string error;
            if (!context.Engine.TryTeleportUnit(context.Actor, context.Action.RecordedCellId.Value, out error))
            {
                context.Engine.Events.Record(BattleEventType.MovementRejected, error,
                    unitId: context.Actor.Id, cellId: context.Action.RecordedCellId.Value);
            }
        }
    }

    internal sealed class MirrorDamageTypeEffect : EffectDefinition<EmptyEffectParameters>
    {
        public override string Id
        {
            get { return EffectIds.MirrorDamageType; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.MirrorDamageType; }
        }

        protected override void Execute(EffectContext context, EmptyEffectParameters parameters)
        {
            context.Engine.MirrorDamageActive = true;
        }
    }

    public sealed class InterruptMoveIntentParameters : EffectParameters
    {
        public InterruptMoveIntentParameters(int radius)
        {
            if (radius < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(radius), radius, "radius must be non-negative.");
            }
            Radius = radius;
        }

        public int Radius { get; }
    }

    internal sealed class InterruptMoveIntentEffect : EffectDefinition<InterruptMoveIntentParameters>
    {
        public override string Id
        {
            get { return EffectIds.InterruptMoveIntent; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.InterruptMoveIntent; }
        }

        protected override void Execute(EffectContext context, InterruptMoveIntentParameters parameters)
        {
            if (context.Actor == null || !context.Actor.IsAlive)
            {
                return;
            }
            HexCell actorCell;
            if (!context.Engine.Map.TryGetCell(context.Actor.CellId, out actorCell))
            {
                return;
            }
            IReadOnlyList<BattleUnit> enemies = context.Engine.GetAliveEnemies();
            for (int i = 0; i < enemies.Count; i++)
            {
                BattleUnit enemy = enemies[i];
                HexCell enemyCell;
                if (!context.Engine.Map.TryGetCell(enemy.CellId, out enemyCell) ||
                    enemyCell.Plane != actorCell.Plane ||
                    actorCell.Coord.DistanceTo(enemyCell.Coord) > parameters.Radius)
                {
                    continue;
                }
                if (!EnemyIntentQueries.HasMoveStep(enemy))
                {
                    continue;
                }
                enemy.CurrentIntent = null;
                context.Engine.Events.Record(BattleEventType.ModuleEvent,
                    "Interrupted move intent of " + enemy.Name,
                    unitId: enemy.Id, tag: "intent.interrupted");
            }
        }
    }

    public sealed class IaiSplashParameters : EffectParameters
    {
        public IaiSplashParameters(int radius = 2)
        {
            if (radius <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(radius), radius, "radius must be positive.");
            }
            Radius = radius;
        }

        public int Radius { get; }
    }

    internal sealed class ModifyIaiSplashEffect : EffectDefinition<IaiSplashParameters>
    {
        public override string Id
        {
            get { return EffectIds.ModifyIaiSplash; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.ModifyIaiSplash; }
        }

        protected override void Execute(EffectContext context, IaiSplashParameters parameters)
        {
            context.Engine.IaiSplashActive = true;
            context.Engine.IaiSplashRadius = parameters.Radius;
        }
    }

    internal sealed class ModifyIaiBehindEffect : EffectDefinition<EmptyEffectParameters>
    {
        public override string Id
        {
            get { return EffectIds.ModifyIaiBehind; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.ModifyIaiBehind; }
        }

        protected override void Execute(EffectContext context, EmptyEffectParameters parameters)
        {
            context.Engine.IaiBehindTargetActive = true;
        }
    }

    public sealed class IaiDamageBonusParameters : EffectParameters
    {
        public IaiDamageBonusParameters(int bonus)
        {
            Bonus = bonus;
        }

        public int Bonus { get; }
    }

    internal sealed class ModifyIaiDamageEffect : EffectDefinition<IaiDamageBonusParameters>
    {
        public override string Id
        {
            get { return EffectIds.ModifyIaiDamage; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.ModifyIaiDamage; }
        }

        protected override void Execute(EffectContext context, IaiDamageBonusParameters parameters)
        {
            context.Engine.IaiDamageBonus += parameters.Bonus;
        }
    }

    internal sealed class DoubleCounterDamageEffect : EffectDefinition<EmptyEffectParameters>
    {
        public override string Id
        {
            get { return EffectIds.DoubleCounterDamage; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.DoubleCounterDamage; }
        }

        protected override void Execute(EffectContext context, EmptyEffectParameters parameters)
        {
            context.Engine.CounterDamageDoubleActive = true;
        }
    }

    internal sealed class GainIaiOnCounterEffect : EffectDefinition<EmptyEffectParameters>
    {
        public override string Id
        {
            get { return EffectIds.GainIaiOnCounter; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.GainIaiOnCounter; }
        }

        protected override void Execute(EffectContext context, EmptyEffectParameters parameters)
        {
            context.Engine.GainIaiOnCounterActive = true;
        }
    }

    internal sealed class ArmNextInsightDoubleEffect : EffectDefinition<EmptyEffectParameters>
    {
        public override string Id
        {
            get { return EffectIds.ArmNextInsightDouble; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.ArmNextInsightDouble; }
        }

        protected override void Execute(EffectContext context, EmptyEffectParameters parameters)
        {
            context.Engine.TurnState.NextInsightDoubleArmed = true;
        }
    }

    internal sealed class PlayExhaustedIaiEffect : EffectDefinition<EmptyEffectParameters>
    {
        public override string Id
        {
            get { return EffectIds.PlayExhaustedIai; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.PlayExhaustedIai; }
        }

        protected override void Execute(EffectContext context, EmptyEffectParameters parameters)
        {
            if (context.Actor == null || context.TargetUnit == null || !context.TargetUnit.IsAlive)
            {
                return;
            }
            ActionDefinition iai = context.Engine.ResolveActionDefinition("01015");
            int baseAmount = FindIaiDamage(context, iai);
            if (baseAmount <= 0)
            {
                return;
            }
            var copies = new List<ActionInstance>();
            IReadOnlyList<ActionInstance> exhaust = context.Engine.Cards.ExhaustPile;
            for (int i = 0; i < exhaust.Count; i++)
            {
                if (exhaust[i] != null && exhaust[i].Definition != null &&
                    exhaust[i].Definition.Id == "01015")
                {
                    copies.Add(exhaust[i]);
                }
            }
            for (int i = 0; i < copies.Count; i++)
            {
                if (!context.TargetUnit.IsAlive || context.Engine.IsBattleEnded)
                {
                    break;
                }
                context.Engine.Damage.Deal(new DamageSegment
                {
                    Target = context.TargetUnit,
                    Source = context.Actor,
                    Amount = baseAmount,
                    Type = DamageType.Normal,
                    Origin = DamageOrigin.CardEffect,
                    Description = context.Definition.Name + " → 居合"
                });
            }
        }

        private static int FindIaiDamage(EffectContext context, ActionDefinition iai)
        {
            IReadOnlyList<EffectUse> effects = iai.Effects;
            for (int i = 0; i < effects.Count; i++)
            {
                DamageSingleParameters damage = effects[i].Parameters as DamageSingleParameters;
                if (damage != null)
                {
                    return damage.Amount.EvaluateInt(context) + context.Engine.IaiDamageBonus;
                }
            }
            return 0;
        }
    }

    internal sealed class DoubleMovementLimitEffect : EffectDefinition<EmptyEffectParameters>
    {
        public override string Id
        {
            get { return EffectIds.DoubleMovementLimit; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.DoubleMovementLimit; }
        }

        protected override void Execute(EffectContext context, EmptyEffectParameters parameters)
        {
            context.Engine.TurnState.DoubleMovementLimit = true;
        }
    }

    internal sealed class PlayWhenDiscardedEffect :
        EffectDefinition<EmptyEffectParameters>,
        IPlayWhenDiscardedEffect
    {
        public override string Id
        {
            get { return EffectIds.PlayWhenDiscarded; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.PlayWhenDiscarded; }
        }

        protected override void Execute(EffectContext context, EmptyEffectParameters parameters)
        {
            // This is a passive card marker. It is consumed by CardPileService when the card
            // is discarded from hand.
        }
    }

    internal sealed class CostZeroWhenCounterMarkedEffect :
        EffectDefinition<EmptyEffectParameters>,
        ICostRuleEffect
    {
        public override string Id
        {
            get { return EffectIds.CostZeroWhenCounterMarked; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.CostRule; }
        }

        public double AdjustBaseCost(BattleEngine engine, ActionInstance card, EffectParameters parameters, double baseCost)
        {
            return baseCost;
        }

        public bool ForcesZeroCost(BattleEngine engine, ActionInstance card, EffectParameters parameters)
        {
            return card != null && card.HasTag(BattleTags.CounterPrepared);
        }

        protected override void Execute(EffectContext context, EmptyEffectParameters parameters)
        {
            // Cost rules are consumed before payment.
        }
    }

    public sealed class CostReductionPerDiscardParameters : EffectParameters
    {
        public CostReductionPerDiscardParameters(int amount)
        {
            if (amount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), amount, "amount must be non-negative.");
            }
            Amount = amount;
        }

        public int Amount { get; }
    }

    internal sealed class CostReductionPerDiscardEffect :
        EffectDefinition<CostReductionPerDiscardParameters>,
        ICostRuleEffect
    {
        public override string Id
        {
            get { return EffectIds.CostReductionPerDiscard; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.CostRule; }
        }

        public double AdjustBaseCost(BattleEngine engine, ActionInstance card, EffectParameters parameters, double baseCost)
        {
            if (engine == null)
            {
                return baseCost;
            }
            CostReductionPerDiscardParameters typed = parameters as CostReductionPerDiscardParameters;
            int amount = typed != null ? typed.Amount : 0;
            return Math.Max(0d, baseCost - amount * engine.TurnState.CardsDiscardedThisTurn);
        }

        public bool ForcesZeroCost(BattleEngine engine, ActionInstance card, EffectParameters parameters)
        {
            return false;
        }

        protected override void Execute(EffectContext context, CostReductionPerDiscardParameters parameters)
        {
            // Cost rules are consumed before payment.
        }
    }

    public sealed class DamagePerInsightInHandParameters : EffectParameters
    {
        public DamagePerInsightInHandParameters(ValueExpression amount, DamageType type)
        {
            if (amount == null)
            {
                throw new ArgumentNullException(nameof(amount));
            }
            if (!Enum.IsDefined(typeof(DamageType), type))
            {
                throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown damage type.");
            }
            Amount = amount;
            Type = type;
        }

        public ValueExpression Amount { get; }

        public DamageType Type { get; }
    }

    internal sealed class DamagePerInsightInHandEffect : EffectDefinition<DamagePerInsightInHandParameters>
    {
        public override string Id
        {
            get { return EffectIds.DamagePerInsightInHand; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.DamagePerInsightInHand; }
        }

        protected override void Execute(EffectContext context, DamagePerInsightInHandParameters parameters)
        {
            if (context.Actor == null || context.TargetUnit == null || !context.TargetUnit.IsAlive)
            {
                return;
            }
            int count = 0;
            IReadOnlyList<ActionInstance> hand = context.Engine.Cards.Hand;
            for (int i = 0; i < hand.Count; i++)
            {
                if (hand[i] != null && hand[i].Definition != null &&
                    hand[i].Definition.Category == ActionCategory.Insight)
                {
                    count++;
                }
            }
            int amount = parameters.Amount.EvaluateInt(context);
            if (amount <= 0)
            {
                return;
            }
            for (int i = 0; i < count; i++)
            {
                if (!context.TargetUnit.IsAlive || context.Engine.IsBattleEnded)
                {
                    break;
                }
                context.Engine.Damage.Deal(new DamageSegment
                {
                    Target = context.TargetUnit,
                    Source = context.Actor,
                    Amount = amount,
                    Type = parameters.Type,
                    Origin = DamageOrigin.CardEffect,
                    Description = context.Definition.Name
                });
            }
        }
    }

    public sealed class DamageAreaShieldBreakRepeatParameters : EffectParameters
    {
        public DamageAreaShieldBreakRepeatParameters(ValueExpression amount, DamageType type)
        {
            if (amount == null)
            {
                throw new ArgumentNullException(nameof(amount));
            }
            if (!Enum.IsDefined(typeof(DamageType), type))
            {
                throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown damage type.");
            }
            Amount = amount;
            Type = type;
        }

        public ValueExpression Amount { get; }

        public DamageType Type { get; }
    }

    internal sealed class DamageAreaShieldBreakRepeatEffect :
        EffectDefinition<DamageAreaShieldBreakRepeatParameters>
    {
        public override string Id
        {
            get { return EffectIds.DamageAreaShieldBreakRepeat; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.DamageAreaShieldBreakRepeat; }
        }

        protected override void Execute(EffectContext context, DamageAreaShieldBreakRepeatParameters parameters)
        {
            if (context.Actor == null)
            {
                return;
            }
            int amount = parameters.Amount.EvaluateInt(context);
            if (amount <= 0)
            {
                return;
            }
            IReadOnlyList<RegionPlacement> placements =
                context.GetAreaCells(context.CenterCellId, null);
            int pendingWaves = 1;
            while (pendingWaves > 0 && !context.Engine.IsBattleEnded)
            {
                pendingWaves--;
                int breaks = 0;
                var hit = new HashSet<int>();
                for (int i = 0; i < placements.Count; i++)
                {
                    BattleUnit unit = context.Engine.Board.GetUnitAt(placements[i].MapCellId);
                    if (unit == null || !unit.IsAlive || unit.Team != Team.Enemy || !hit.Add(unit.Id))
                    {
                        continue;
                    }
                    bool hadShield = unit.Shield > 0;
                    context.Engine.Damage.Deal(new DamageSegment
                    {
                        Target = unit,
                        Source = context.Actor,
                        Amount = amount,
                        Type = parameters.Type,
                        Origin = DamageOrigin.CardEffect,
                        Description = context.Definition.Name
                    });
                    if (hadShield && unit.Shield <= 0)
                    {
                        breaks++;
                    }
                    if (context.Engine.IsBattleEnded)
                    {
                        return;
                    }
                }
                pendingWaves += breaks;
                if (pendingWaves > 12)
                {
                    pendingWaves = 12;
                }
            }
        }
    }

    public sealed class SectorDamageParameters : EffectParameters
    {
        public SectorDamageParameters(
            int radius,
            int angleDegrees,
            ValueExpression amount,
            DamageType type)
        {
            if (radius <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(radius), radius, "radius must be positive.");
            }
            if (angleDegrees <= 0 || angleDegrees > 360)
            {
                throw new ArgumentOutOfRangeException(nameof(angleDegrees), angleDegrees, "angle must be within 1..360.");
            }
            if (amount == null)
            {
                throw new ArgumentNullException(nameof(amount));
            }
            if (!Enum.IsDefined(typeof(DamageType), type))
            {
                throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown damage type.");
            }
            Radius = radius;
            AngleDegrees = angleDegrees;
            Amount = amount;
            Type = type;
        }

        public int Radius { get; }

        public int AngleDegrees { get; }

        public ValueExpression Amount { get; }

        public DamageType Type { get; }
    }

    internal sealed class SectorDamageEffect : EffectDefinition<SectorDamageParameters>
    {
        public override string Id
        {
            get { return EffectIds.SectorDamage; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.SectorDamage; }
        }

        protected override void Execute(EffectContext context, SectorDamageParameters parameters)
        {
            if (context.Actor == null || !context.Actor.IsAlive)
            {
                return;
            }
            HexCell actorCell;
            HexCell aimCell;
            if (!context.Engine.Map.TryGetCell(context.Actor.CellId, out actorCell) ||
                !context.Engine.Map.TryGetCell(context.CenterCellId, out aimCell) ||
                actorCell.Plane != aimCell.Plane ||
                actorCell.Coord == aimCell.Coord)
            {
                return;
            }
            double aimAngle = AngleOf(actorCell.Coord, aimCell.Coord);
            double halfAngle = parameters.AngleDegrees * Math.PI / 360.0;
            int amount = parameters.Amount.EvaluateInt(context);
            if (amount <= 0)
            {
                return;
            }

            IReadOnlyList<HexCoord> disk = HexMath.GetDisk(actorCell.Coord, parameters.Radius);
            for (int i = 0; i < disk.Count; i++)
            {
                HexCoord coord = disk[i];
                if (coord == actorCell.Coord)
                {
                    continue;
                }
                double delta = Math.Abs(NormalizeAngle(AngleOf(actorCell.Coord, coord) - aimAngle));
                if (delta > halfAngle + 1e-9)
                {
                    continue;
                }
                HexCell cell;
                if (!context.Engine.Map.TryGetCellAt(coord, actorCell.Plane, out cell))
                {
                    continue;
                }
                BattleUnit unit = context.Engine.Board.GetUnitAt(cell.Id);
                if (unit == null || !unit.IsAlive || unit.Team != Team.Enemy)
                {
                    continue;
                }
                context.Engine.Damage.Deal(new DamageSegment
                {
                    Target = unit,
                    Source = context.Actor,
                    Amount = amount,
                    Type = parameters.Type,
                    Origin = DamageOrigin.CardEffect,
                    Description = context.Definition.Name
                });
                if (context.Engine.IsBattleEnded)
                {
                    return;
                }
            }
        }

        private static double AngleOf(HexCoord origin, HexCoord target)
        {
            double dx = (target.Q - origin.Q) + (target.R - origin.R) * 0.5;
            double dy = (target.R - origin.R) * Math.Sqrt(3.0) * 0.5;
            return Math.Atan2(dy, dx);
        }

        private static double NormalizeAngle(double angle)
        {
            while (angle > Math.PI)
            {
                angle -= Math.PI * 2.0;
            }
            while (angle < -Math.PI)
            {
                angle += Math.PI * 2.0;
            }
            return angle;
        }
    }

    /// <summary>Shared singleton registrations for the second-wave card mechanics.</summary>
    public static class AdvancedEffects
    {
        public static IEffectDefinition DiscardSelectedHandCards { get; }
        public static IEffectDefinition DiscardDeferredHandCard { get; }
        public static IEffectDefinition MoveAwayFromTarget { get; }
        public static IEffectDefinition ScheduleSecondaryCard { get; }
        public static IEffectDefinition TeleportRecorded { get; }
        public static IEffectDefinition MirrorDamageType { get; }
        public static IEffectDefinition InterruptMoveIntent { get; }
        public static IEffectDefinition ModifyIaiSplash { get; }
        public static IEffectDefinition ModifyIaiBehind { get; }
        public static IEffectDefinition ModifyIaiDamage { get; }
        public static IEffectDefinition DoubleCounterDamage { get; }
        public static IEffectDefinition GainIaiOnCounter { get; }
        public static IEffectDefinition ArmNextInsightDouble { get; }
        public static IEffectDefinition PlayExhaustedIai { get; }
        public static IEffectDefinition DoubleMovementLimit { get; }
        public static IEffectDefinition PlayWhenDiscarded { get; }
        public static IEffectDefinition CostZeroWhenCounterMarked { get; }
        public static IEffectDefinition CostReductionPerDiscard { get; }
        public static IEffectDefinition DamagePerInsightInHand { get; }
        public static IEffectDefinition DamageAreaShieldBreakRepeat { get; }
        public static IEffectDefinition SectorDamage { get; }

        public static IReadOnlyList<IEffectDefinition> All { get; }

        static AdvancedEffects()
        {
            DiscardSelectedHandCards = new DiscardSelectedHandCardsEffect();
            DiscardDeferredHandCard = new DiscardDeferredHandCardEffect();
            MoveAwayFromTarget = new MoveAwayFromTargetEffect();
            ScheduleSecondaryCard = new ScheduleSecondaryCardEffect();
            TeleportRecorded = new TeleportRecordedEffect();
            MirrorDamageType = new MirrorDamageTypeEffect();
            InterruptMoveIntent = new InterruptMoveIntentEffect();
            ModifyIaiSplash = new ModifyIaiSplashEffect();
            ModifyIaiBehind = new ModifyIaiBehindEffect();
            ModifyIaiDamage = new ModifyIaiDamageEffect();
            DoubleCounterDamage = new DoubleCounterDamageEffect();
            GainIaiOnCounter = new GainIaiOnCounterEffect();
            ArmNextInsightDouble = new ArmNextInsightDoubleEffect();
            PlayExhaustedIai = new PlayExhaustedIaiEffect();
            DoubleMovementLimit = new DoubleMovementLimitEffect();
            PlayWhenDiscarded = new PlayWhenDiscardedEffect();
            CostZeroWhenCounterMarked = new CostZeroWhenCounterMarkedEffect();
            CostReductionPerDiscard = new CostReductionPerDiscardEffect();
            DamagePerInsightInHand = new DamagePerInsightInHandEffect();
            DamageAreaShieldBreakRepeat = new DamageAreaShieldBreakRepeatEffect();
            SectorDamage = new SectorDamageEffect();
            All = Array.AsReadOnly(new[]
            {
                DiscardSelectedHandCards,
                DiscardDeferredHandCard,
                MoveAwayFromTarget,
                ScheduleSecondaryCard,
                TeleportRecorded,
                MirrorDamageType,
                InterruptMoveIntent,
                ModifyIaiSplash,
                ModifyIaiBehind,
                ModifyIaiDamage,
                DoubleCounterDamage,
                GainIaiOnCounter,
                ArmNextInsightDouble,
                PlayExhaustedIai,
                DoubleMovementLimit,
                PlayWhenDiscarded,
                CostZeroWhenCounterMarked,
                CostReductionPerDiscard,
                DamagePerInsightInHand,
                DamageAreaShieldBreakRepeat,
                SectorDamage
            });
        }
    }
}
