using System;
using System.Collections.Generic;
using Unfreeze.Eternity.Map.Queries;

namespace Unfreeze.Eternity.Battle
{
    internal static class EffectValueRules
    {
        public static void RequireNonNegativeConstant(ValueExpression expression, string parameterName)
        {
            if (expression == null)
            {
                throw new ArgumentNullException(parameterName);
            }
            double value;
            if (expression.TryGetConstant(out value) && value < 0)
            {
                throw new ArgumentOutOfRangeException(
                    parameterName,
                    value,
                    parameterName + " must be non-negative.");
            }
        }

        public static void RequireValidVariableName(string name, string parameterName)
        {
            if (name == null)
            {
                return;
            }
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("Variable name must be non-empty.", parameterName);
            }
            if (EffectValueVariables.IsBuiltIn(name))
            {
                throw new ArgumentException(
                    "Variable '" + name + "' is reserved for a built-in effect value.",
                    parameterName);
            }
        }
    }

    public sealed class DamageSingleParameters : EffectParameters
    {
        public DamageSingleParameters(int amount, DamageType type)
            : this(ValueExpression.Constant(amount), type)
        {
        }

        public DamageSingleParameters(ValueExpression amount, DamageType type)
        {
            EffectValueRules.RequireNonNegativeConstant(amount, nameof(amount));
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

    public sealed class DamageAreaParameters : EffectParameters
    {
        public DamageAreaParameters(
            int amount,
            DamageType type,
            Team? targetTeam = Team.Enemy,
            bool centerOnActor = false)
            : this(ValueExpression.Constant(amount), type, targetTeam, centerOnActor)
        {
        }

        public DamageAreaParameters(
            ValueExpression amount,
            DamageType type,
            Team? targetTeam = Team.Enemy,
            bool centerOnActor = false)
        {
            EffectValueRules.RequireNonNegativeConstant(amount, nameof(amount));
            if (!Enum.IsDefined(typeof(DamageType), type))
            {
                throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown damage type.");
            }
            if (targetTeam.HasValue && !Enum.IsDefined(typeof(Team), targetTeam.Value))
            {
                throw new ArgumentOutOfRangeException(nameof(targetTeam), targetTeam, "Unknown team.");
            }
            Amount = amount;
            Type = type;
            TargetTeam = targetTeam;
            CenterOnActor = centerOnActor;
        }

        public ValueExpression Amount { get; }

        public DamageType Type { get; }

        public Team? TargetTeam { get; }

        /// <summary>Center the area on the actor's current cell after movement/teleport effects.</summary>
        public bool CenterOnActor { get; }
    }

    public sealed class DrawCardsParameters : EffectParameters
    {
        public DrawCardsParameters(int count)
            : this(ValueExpression.Constant(count))
        {
        }

        public DrawCardsParameters(ValueExpression count)
        {
            EffectValueRules.RequireNonNegativeConstant(count, nameof(count));
            Count = count;
        }

        public ValueExpression Count { get; }
    }

    public sealed class GainTimeRulerParameters : EffectParameters
    {
        public GainTimeRulerParameters(int amount)
            : this(ValueExpression.Constant(amount))
        {
        }

        public GainTimeRulerParameters(ValueExpression amount)
        {
            if (amount == null)
            {
                throw new ArgumentNullException(nameof(amount));
            }
            Amount = amount;
        }

        public ValueExpression Amount { get; }
    }

    public sealed class AddCostModifierParameters : EffectParameters
    {
        public AddCostModifierParameters(CostModifierKind kind, int value, string source = null)
            : this(kind, ValueExpression.Constant(value), source)
        {
        }

        public AddCostModifierParameters(CostModifierKind kind, ValueExpression value, string source = null)
        {
            if (!Enum.IsDefined(typeof(CostModifierKind), kind))
            {
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown cost modifier kind.");
            }
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }
            Kind = kind;
            Value = value;
            Source = source;
        }

        public CostModifierKind Kind { get; }

        public ValueExpression Value { get; }

        public string Source { get; }
    }

    public sealed class SetDispositionParameters : EffectParameters
    {
        public SetDispositionParameters(CardDisposition disposition)
        {
            if (!Enum.IsDefined(typeof(CardDisposition), disposition))
            {
                throw new ArgumentOutOfRangeException(nameof(disposition), disposition, "Unknown card disposition.");
            }
            Disposition = disposition;
        }

        public CardDisposition Disposition { get; }
    }

    public sealed class MovePathParameters : EffectParameters
    {
        public MovePathParameters(int maxSteps, MovementTraits extraTraits = MovementTraits.None)
        {
            if (maxSteps < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxSteps), maxSteps, "maxSteps must be non-negative.");
            }
            if ((extraTraits & ~MovementTraits.Ghost) != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(extraTraits), extraTraits, "Unknown movement traits.");
            }
            MaxSteps = maxSteps;
            ExtraTraits = extraTraits;
        }

        public int MaxSteps { get; }

        public MovementTraits ExtraTraits { get; }
    }

    public sealed class TeleportParameters : EffectParameters
    {
        public TeleportParameters(int cellId)
        {
            if (cellId < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(cellId), cellId, "cellId must be non-negative.");
            }
            CellId = cellId;
        }

        private TeleportParameters()
        {
            CellId = 0;
            UseTargetCell = true;
        }

        /// <summary>Teleports the actor to the action's chosen center (TargetMode.Cell).</summary>
        public static TeleportParameters ToTargetCell()
        {
            return new TeleportParameters();
        }

        public int CellId { get; }

        public bool UseTargetCell { get; }
    }

    public sealed class ApplyStatusParameters : EffectParameters
    {
        public ApplyStatusParameters(
            string statusId,
            int durationRounds,
            StatusTargetKind target = StatusTargetKind.TargetUnit,
            int stacks = 1)
        {
            if (string.IsNullOrWhiteSpace(statusId))
            {
                throw new ArgumentException("Status id must be non-empty.", nameof(statusId));
            }
            if (durationRounds == 0 || durationRounds < -1)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(durationRounds),
                    durationRounds,
                    "Use -1 for permanent or a positive number of rounds.");
            }
            if (!Enum.IsDefined(typeof(StatusTargetKind), target))
            {
                throw new ArgumentOutOfRangeException(nameof(target), target, "Unknown status target kind.");
            }
            if (stacks <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(stacks), stacks, "Stacks must be positive.");
            }
            StatusId = statusId;
            DurationRounds = durationRounds;
            Target = target;
            Stacks = stacks;
        }

        public string StatusId { get; }

        public int DurationRounds { get; }

        public StatusTargetKind Target { get; }

        public int Stacks { get; }
    }

    public sealed class GenerateCardsParameters : EffectParameters
    {
        public GenerateCardsParameters(string generatedActionId, int count, CardZone destination = CardZone.Hand)
            : this(generatedActionId, ValueExpression.Constant(count), destination)
        {
        }

        public GenerateCardsParameters(
            string generatedActionId,
            ValueExpression count,
            CardZone destination = CardZone.Hand)
        {
            if (string.IsNullOrWhiteSpace(generatedActionId))
            {
                throw new ArgumentException("Generated action id must be non-empty.", nameof(generatedActionId));
            }
            EffectValueRules.RequireNonNegativeConstant(count, nameof(count));
            switch (destination)
            {
                case CardZone.Draw:
                case CardZone.Hand:
                case CardZone.Discard:
                case CardZone.Exhaust:
                case CardZone.Attached:
                    break;
                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(destination), destination, "Objects cannot be generated directly into this zone.");
            }
            GeneratedActionId = generatedActionId;
            Count = count;
            Destination = destination;
        }

        public string GeneratedActionId { get; }

        public ValueExpression Count { get; }

        public CardZone Destination { get; }
    }

    internal sealed class DamageSingleEffect : EffectDefinition<DamageSingleParameters>
    {
        public override string Id
        {
            get { return EffectIds.DamageSingle; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.DamageSingle; }
        }

        protected override void Execute(EffectContext context, DamageSingleParameters parameters)
        {
            BattleUnit target = context.TargetUnit;
            if (target == null || !target.IsAlive || context.Actor == null)
            {
                return;
            }
            int amount = parameters.Amount.EvaluateInt(context);
            if (context.Definition.Id == "01015" && context.Engine.IaiDamageBonus != 0)
            {
                amount += context.Engine.IaiDamageBonus;
            }
            if (amount <= 0)
            {
                return;
            }
            context.Engine.Damage.Deal(new DamageSegment
            {
                Target = target,
                Source = context.Actor,
                Amount = amount,
                Type = parameters.Type,
                Origin = DamageOrigin.CardEffect,
                Description = context.Definition.Name
            });
            context.RecordTargetDamaged(target);
        }
    }

    internal sealed class DamageAreaEffect : EffectDefinition<DamageAreaParameters>
    {
        public override string Id
        {
            get { return EffectIds.DamageArea; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.DamageArea; }
        }

        protected override void Execute(EffectContext context, DamageAreaParameters parameters)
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
            int centerCellId = parameters.CenterOnActor && context.Actor != null
                ? context.Actor.CellId
                : context.CenterCellId;
            IReadOnlyList<RegionPlacement> placements =
                context.GetAreaCells(centerCellId, null);
            var hit = new HashSet<int>();
            for (int i = 0; i < placements.Count; i++)
            {
                BattleUnit unit = context.Engine.Board.GetUnitAt(placements[i].MapCellId);
                if (unit == null || !unit.IsAlive)
                {
                    continue;
                }
                if (parameters.TargetTeam.HasValue && unit.Team != parameters.TargetTeam.Value)
                {
                    continue;
                }
                if (!hit.Add(unit.Id))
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
                context.RecordTargetDamaged(unit);
                if (context.Engine.IsBattleEnded)
                {
                    return;
                }
            }
        }
    }

    internal sealed class DrawCardsEffect : EffectDefinition<DrawCardsParameters>
    {
        public override string Id
        {
            get { return EffectIds.DrawCards; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.DrawCards; }
        }

        protected override void Execute(EffectContext context, DrawCardsParameters parameters)
        {
            int count = parameters.Count.EvaluateInt(context);
            if (count > 0)
            {
                context.Engine.Cards.Draw(count);
            }
        }
    }

    public sealed class DiscardAllHandParameters : EffectParameters
    {
        public DiscardAllHandParameters(string countVariable = null)
        {
            EffectValueRules.RequireValidVariableName(countVariable, nameof(countVariable));
            CountVariable = countVariable;
        }

        /// <summary>Optional step variable receiving the number of cards discarded.</summary>
        public string CountVariable { get; }
    }

    internal sealed class DiscardAllHandEffect : EffectDefinition<DiscardAllHandParameters>
    {
        public override string Id
        {
            get { return EffectIds.DiscardAllHand; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.DiscardAllHand; }
        }

        protected override void Execute(EffectContext context, DiscardAllHandParameters parameters)
        {
            int count = context.Engine.Cards.Hand.Count;
            context.Engine.Cards.DiscardAllHand();
            if (parameters.CountVariable != null)
            {
                context.SetVariable(parameters.CountVariable, count);
            }
        }
    }

    internal sealed class GainTimeRulerEffect : EffectDefinition<GainTimeRulerParameters>
    {
        public override string Id
        {
            get { return EffectIds.GainTimeRuler; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.GainTimeRuler; }
        }

        protected override void Execute(EffectContext context, GainTimeRulerParameters parameters)
        {
            context.Engine.TimeRuler.Add(parameters.Amount.EvaluateInt(context));
        }
    }

    internal sealed class AddCostModifierEffect : EffectDefinition<AddCostModifierParameters>
    {
        public override string Id
        {
            get { return EffectIds.AddCostModifier; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.AddCostModifier; }
        }

        protected override void Execute(EffectContext context, AddCostModifierParameters parameters)
        {
            context.Engine.TurnState.AddCostModifier(
                parameters.Kind,
                parameters.Value.EvaluateInt(context),
                parameters.Source ?? context.Definition.Name);
        }
    }

    internal sealed class BlockDrawEffect : EffectDefinition<EmptyEffectParameters>
    {
        public override string Id
        {
            get { return EffectIds.BlockDraw; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.BlockDraw; }
        }

        protected override void Execute(EffectContext context, EmptyEffectParameters parameters)
        {
            context.Engine.TurnState.BlockDraw();
        }
    }

    internal sealed class SetDispositionEffect : EffectDefinition<SetDispositionParameters>
    {
        public override string Id
        {
            get { return EffectIds.SetDisposition; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.SetDisposition; }
        }

        protected override void Execute(EffectContext context, SetDispositionParameters parameters)
        {
            context.SetDisposition(parameters.Disposition);
        }
    }

    internal sealed class MovePathEffect : EffectDefinition<MovePathParameters>
    {
        public override string Id
        {
            get { return EffectIds.MovePath; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.MovePath; }
        }

        protected override void Execute(EffectContext context, MovePathParameters parameters)
        {
            if (context.Actor == null || !context.Actor.IsAlive || parameters.MaxSteps == 0)
            {
                return;
            }
            List<int> path = context.Request.MovePath;
            if (path == null || path.Count == 0)
            {
                return;
            }
            MovementTraits traits = context.Definition.MovementTraits | parameters.ExtraTraits;
            int consumed;
            context.Engine.MoveUnitAlongPath(
                context.Actor,
                path,
                context.MovePathCursor,
                context.Engine.GetMovementStepLimit(parameters.MaxSteps),
                traits,
                out consumed);
            context.MovePathCursor += consumed;
        }
    }

    internal sealed class TeleportEffect : EffectDefinition<TeleportParameters>
    {
        public override string Id
        {
            get { return EffectIds.Teleport; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.Teleport; }
        }

        protected override void Execute(EffectContext context, TeleportParameters parameters)
        {
            if (context.Actor == null || !context.Actor.IsAlive)
            {
                return;
            }
            int cellId = parameters.UseTargetCell ? context.CenterCellId : parameters.CellId;
            string error;
            if (!context.Engine.TryTeleportUnit(context.Actor, cellId, out error))
            {
                context.Engine.Events.Record(
                    BattleEventType.MovementRejected,
                    error,
                    unitId: context.Actor.Id,
                    cellId: cellId);
            }
        }
    }

    internal sealed class ApplyStatusEffect : EffectDefinition<ApplyStatusParameters>
    {
        public override string Id
        {
            get { return EffectIds.ApplyStatus; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.ApplyStatus; }
        }

        protected override void Execute(EffectContext context, ApplyStatusParameters parameters)
        {
            BattleUnit target = parameters.Target == StatusTargetKind.Actor ? context.Actor : context.TargetUnit;
            if (target == null || !target.IsAlive)
            {
                return;
            }
            bool foundExisting = false;
            for (int i = 0; i < target.Statuses.Count; i++)
            {
                StatusInstance status = target.Statuses[i];
                if (!string.Equals(status.StatusId, parameters.StatusId, StringComparison.Ordinal))
                {
                    continue;
                }
                foundExisting = true;
                if (parameters.DurationRounds == -1)
                {
                    status.RemainingRounds = -1;
                }
                else if (status.RemainingRounds >= 0)
                {
                    status.RemainingRounds += parameters.DurationRounds;
                }
            }
            if (foundExisting)
            {
                // Reapplying a status adds the new duration to the remaining rounds; it does
                // not add a second status instance or stack its value.
                return;
            }
            context.Engine.AddStatus(
                target,
                parameters.StatusId,
                parameters.DurationRounds,
                parameters.Stacks,
                context.Actor);
        }
    }

    internal sealed class GenerateCardsEffect : EffectDefinition<GenerateCardsParameters>
    {
        public override string Id
        {
            get { return EffectIds.GenerateCards; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.GenerateCards; }
        }

        protected override void ValidateRuntime(BattleEngine engine, GenerateCardsParameters parameters)
        {
            engine.ResolveActionDefinition(parameters.GeneratedActionId);
        }

        protected override void Execute(EffectContext context, GenerateCardsParameters parameters)
        {
            ActionDefinition generated = context.Engine.ResolveActionDefinition(parameters.GeneratedActionId);
            int count = parameters.Count.EvaluateInt(context);
            for (int i = 0; i < count; i++)
            {
                ActionInstance card = context.Engine.Cards.CreateCard(generated);
                context.Engine.Cards.PlaceCard(card, parameters.Destination, true);
            }
        }
    }

    /// <summary>Built-in, shared singletons for the general battle effect primitives.</summary>
    public static class BasicEffects
    {
        public static IEffectDefinition DamageSingle { get; }
        public static IEffectDefinition DamageArea { get; }
        public static IEffectDefinition DrawCards { get; }
        public static IEffectDefinition DiscardAllHand { get; }
        public static IEffectDefinition GainTimeRuler { get; }
        public static IEffectDefinition AddCostModifier { get; }
        public static IEffectDefinition BlockDraw { get; }
        public static IEffectDefinition SetDisposition { get; }
        public static IEffectDefinition MovePath { get; }
        public static IEffectDefinition Teleport { get; }
        public static IEffectDefinition ApplyStatus { get; }
        public static IEffectDefinition GenerateCards { get; }
        public static IEffectDefinition DrawToHandSize { get; }
        public static IEffectDefinition ExhaustHandCardsByTag { get; }
        public static IEffectDefinition ExhaustSelectedHandCards { get; }
        public static IEffectDefinition MoveWithDamage { get; }
        public static IEffectDefinition RefundTimeRuler { get; }
        public static IEffectDefinition SetInstanceCost { get; }
        public static IEffectDefinition SummonUnit { get; }
        public static IEffectDefinition Sequence { get; }
        public static IEffectDefinition Conditional { get; }
        public static IEffectDefinition Repeat { get; }

        public static IReadOnlyList<IEffectDefinition> All { get; }

        static BasicEffects()
        {
            DamageSingle = new DamageSingleEffect();
            DamageArea = new DamageAreaEffect();
            DrawCards = new DrawCardsEffect();
            DiscardAllHand = new DiscardAllHandEffect();
            GainTimeRuler = new GainTimeRulerEffect();
            AddCostModifier = new AddCostModifierEffect();
            BlockDraw = new BlockDrawEffect();
            SetDisposition = new SetDispositionEffect();
            MovePath = new MovePathEffect();
            Teleport = new TeleportEffect();
            ApplyStatus = new ApplyStatusEffect();
            GenerateCards = new GenerateCardsEffect();
            DrawToHandSize = new DrawToHandSizeEffect();
            ExhaustHandCardsByTag = new ExhaustHandCardsByTagEffect();
            ExhaustSelectedHandCards = new ExhaustSelectedHandCardsEffect();
            MoveWithDamage = new MoveWithDamageEffect();
            RefundTimeRuler = new RefundTimeRulerEffect();
            SetInstanceCost = new SetInstanceCostEffect();
            SummonUnit = new SummonUnitEffect();
            Sequence = new SequenceEffect();
            Conditional = new ConditionalEffect();
            Repeat = new RepeatEffect();
            All = Array.AsReadOnly(new[]
            {
                DamageSingle,
                DamageArea,
                DrawCards,
                DiscardAllHand,
                GainTimeRuler,
                AddCostModifier,
                BlockDraw,
                SetDisposition,
                MovePath,
                Teleport,
                ApplyStatus,
                GenerateCards,
                DrawToHandSize,
                ExhaustHandCardsByTag,
                ExhaustSelectedHandCards,
                MoveWithDamage,
                RefundTimeRuler,
                SetInstanceCost,
                SummonUnit,
                Sequence,
                Conditional,
                Repeat
            });
        }
    }
}
