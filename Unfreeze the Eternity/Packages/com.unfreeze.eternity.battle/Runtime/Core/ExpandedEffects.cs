using System;
using System.Collections.Generic;

namespace Unfreeze.Eternity.Battle
{
    public sealed class DrawToHandSizeParameters : EffectParameters
    {
        public DrawToHandSizeParameters(int handSize)
            : this(ValueExpression.Constant(handSize))
        {
        }

        public DrawToHandSizeParameters(ValueExpression handSize)
        {
            EffectValueRules.RequireNonNegativeConstant(handSize, nameof(handSize));
            HandSize = handSize;
        }

        public ValueExpression HandSize { get; }
    }

    public sealed class ExhaustHandCardsByTagParameters : EffectParameters
    {
        public ExhaustHandCardsByTagParameters(string cardTag, string countVariable = null)
        {
            if (string.IsNullOrWhiteSpace(cardTag))
            {
                throw new ArgumentException("Card tag must be non-empty.", nameof(cardTag));
            }
            EffectValueRules.RequireValidVariableName(countVariable, nameof(countVariable));
            CardTag = cardTag;
            CountVariable = countVariable;
        }

        /// <summary>
        /// Matches a hand card by its action definition id (for example "01015") or a runtime tag.
        /// </summary>
        public string CardTag { get; }

        /// <summary>Optional step variable receiving the number of cards exhausted.</summary>
        public string CountVariable { get; }
    }

    public sealed class ExhaustSelectedHandCardsParameters : EffectParameters
    {
        public ExhaustSelectedHandCardsParameters(
            string countVariable = null,
            int minimumCount = 0,
            int maximumCount = -1)
        {
            if (minimumCount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(minimumCount), minimumCount, "minimumCount must be non-negative.");
            }
            if (maximumCount < -1)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumCount), maximumCount, "maximumCount must be -1 (unlimited) or non-negative.");
            }
            if (maximumCount >= 0 && maximumCount < minimumCount)
            {
                throw new ArgumentException("maximumCount must be at least minimumCount.", nameof(maximumCount));
            }
            EffectValueRules.RequireValidVariableName(countVariable, nameof(countVariable));
            CountVariable = countVariable;
            MinimumCount = minimumCount;
            MaximumCount = maximumCount;
        }

        public string CountVariable { get; }

        public int MinimumCount { get; }

        /// <summary>Upper bound, or -1 for no upper bound.</summary>
        public int MaximumCount { get; }
    }

    public sealed class MoveWithDamageParameters : EffectParameters
    {
        public MoveWithDamageParameters(
            int maxSteps,
            ValueExpression amount,
            DamageType type,
            Team targetTeam = Team.Enemy,
            bool passThroughUnits = true,
            MovementTraits extraTraits = MovementTraits.None)
        {
            if (maxSteps < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxSteps), maxSteps, "maxSteps must be non-negative.");
            }
            EffectValueRules.RequireNonNegativeConstant(amount, nameof(amount));
            if (!Enum.IsDefined(typeof(DamageType), type))
            {
                throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown damage type.");
            }
            if (!Enum.IsDefined(typeof(Team), targetTeam))
            {
                throw new ArgumentOutOfRangeException(nameof(targetTeam), targetTeam, "Unknown team.");
            }
            if ((extraTraits & ~MovementTraits.Ghost) != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(extraTraits), extraTraits, "Unknown movement traits.");
            }
            MaxSteps = maxSteps;
            Amount = amount;
            Type = type;
            TargetTeam = targetTeam;
            PassThroughUnits = passThroughUnits;
            ExtraTraits = extraTraits;
        }

        public int MaxSteps { get; }

        public ValueExpression Amount { get; }

        public DamageType Type { get; }

        public Team TargetTeam { get; }

        /// <summary>
        /// True allows this charge to pass through occupied cells (Ghost-style) while still
        /// respecting terrain. Target-team units in traversed cells take the damage segment.
        /// </summary>
        public bool PassThroughUnits { get; }

        public MovementTraits ExtraTraits { get; }
    }

    public sealed class RefundTimeRulerParameters : EffectParameters
    {
        public RefundTimeRulerParameters(int amount)
            : this(ValueExpression.Constant(amount))
        {
        }

        public RefundTimeRulerParameters(ValueExpression amount)
        {
            if (amount == null)
            {
                throw new ArgumentNullException(nameof(amount));
            }
            Amount = amount;
        }

        public ValueExpression Amount { get; }
    }

    public sealed class SetInstanceCostParameters : EffectParameters
    {
        public SetInstanceCostParameters(int cost)
            : this(ValueExpression.Constant(cost))
        {
        }

        public SetInstanceCostParameters(ValueExpression cost)
        {
            EffectValueRules.RequireNonNegativeConstant(cost, nameof(cost));
            Cost = cost;
        }

        public ValueExpression Cost { get; }
    }

    public sealed class SummonUnitParameters : EffectParameters
    {
        public SummonUnitParameters(
            UnitKind kind,
            Team team,
            int maxHp,
            int shield = 0,
            int speed = 0,
            bool taunt = false,
            int tauntRadius = 1,
            int durationRounds = -1,
            string name = null,
            MovementTraits movementTraits = MovementTraits.None,
            int count = 1)
            : this(
                new SummonUnitTemplate(
                    name,
                    kind,
                    team,
                    maxHp,
                    shield,
                    speed,
                    taunt,
                    tauntRadius,
                    durationRounds,
                    movementTraits),
                count)
        {
        }

        public SummonUnitParameters(SummonUnitTemplate template, int count = 1)
        {
            if (template == null)
            {
                throw new ArgumentNullException(nameof(template));
            }
            if (count != 1)
            {
                throw new NotSupportedException("summon.unit currently supports count = 1 per effect use.");
            }
            Template = template;
            Count = count;
        }

        public SummonUnitTemplate Template { get; }

        public UnitKind Kind
        {
            get { return Template.Kind; }
        }

        public Team Team
        {
            get { return Template.Team; }
        }

        public int MaxHp
        {
            get { return Template.MaxHp; }
        }

        public int Shield
        {
            get { return Template.Shield; }
        }

        public int Speed
        {
            get { return Template.Speed; }
        }

        public bool Taunt
        {
            get { return Template.Taunt; }
        }

        /// <summary>Stored as the stack count of the installed "taunt" status.</summary>
        public int TauntRadius
        {
            get { return Template.TauntRadius; }
        }

        /// <summary>Summon lifetime in full rounds, or -1 for permanent.</summary>
        public int DurationRounds
        {
            get { return Template.DurationRounds; }
        }

        public string Name
        {
            get { return Template.Name; }
        }

        public MovementTraits MovementTraits
        {
            get { return Template.MovementTraits; }
        }

        public int Count { get; }
    }
    internal sealed class DrawToHandSizeEffect : EffectDefinition<DrawToHandSizeParameters>
    {
        public override string Id
        {
            get { return EffectIds.DrawToHandSize; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.DrawToHandSize; }
        }

        protected override void Execute(EffectContext context, DrawToHandSizeParameters parameters)
        {
            int targetSize = parameters.HandSize.EvaluateInt(context);
            int missing = targetSize - context.Engine.Cards.Hand.Count;
            if (missing > 0)
            {
                context.Engine.Cards.Draw(missing);
            }
        }
    }

    internal sealed class ExhaustHandCardsByTagEffect : EffectDefinition<ExhaustHandCardsByTagParameters>
    {
        public override string Id
        {
            get { return EffectIds.ExhaustHandCardsByTag; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.ExhaustHandCardsByTag; }
        }

        protected override void Execute(EffectContext context, ExhaustHandCardsByTagParameters parameters)
        {
            IReadOnlyList<ActionInstance> hand = context.Engine.Cards.Hand;
            var matching = new List<ActionInstance>();
            for (int i = 0; i < hand.Count; i++)
            {
                ActionInstance card = hand[i];
                if (string.Equals(card.Definition.Id, parameters.CardTag, StringComparison.Ordinal) ||
                    card.HasTag(parameters.CardTag))
                {
                    matching.Add(card);
                }
            }
            for (int i = 0; i < matching.Count; i++)
            {
                context.Engine.Cards.Exhaust(matching[i]);
            }
            if (parameters.CountVariable != null)
            {
                context.SetVariable(parameters.CountVariable, matching.Count);
            }
        }
    }

    internal sealed class ExhaustSelectedHandCardsEffect :
        EffectDefinition<ExhaustSelectedHandCardsParameters>,
        IHandSelectionEffect
    {
        public override string Id
        {
            get { return EffectIds.ExhaustSelectedHandCards; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.ExhaustSelectedHandCards; }
        }

        public ActionHandSelectionRequirement GetHandSelectionRequirement(EffectParameters parameters)
        {
            ExhaustSelectedHandCardsParameters typed =
                parameters as ExhaustSelectedHandCardsParameters;
            if (typed == null)
            {
                throw new ArgumentException(
                    "Expected ExhaustSelectedHandCardsParameters.", nameof(parameters));
            }
            return new ActionHandSelectionRequirement(true, typed.MinimumCount, typed.MaximumCount);
        }

        protected override void Execute(EffectContext context, ExhaustSelectedHandCardsParameters parameters)
        {
            List<int> selectedIds = context.Request.SelectedCardIds;
            var selected = new List<ActionInstance>();
            if (selectedIds != null)
            {
                var seen = new HashSet<int>();
                for (int i = 0; i < selectedIds.Count; i++)
                {
                    int cardId = selectedIds[i];
                    if (!seen.Add(cardId))
                    {
                        continue;
                    }
                    ActionInstance card;
                    if (!context.Engine.Cards.TryGetCard(cardId, out card) || card.Zone != CardZone.Hand)
                    {
                        throw new BattleRuleException(
                            "Selected card #" + cardId + " is not a hand card.");
                    }
                    selected.Add(card);
                }
            }
            if (selected.Count < parameters.MinimumCount)
            {
                throw new BattleRuleException(
                    "This effect requires at least " + parameters.MinimumCount +
                    " selected hand card(s), got " + selected.Count + ".");
            }
            if (parameters.MaximumCount >= 0 && selected.Count > parameters.MaximumCount)
            {
                throw new BattleRuleException(
                    "This effect allows at most " + parameters.MaximumCount +
                    " selected hand card(s), got " + selected.Count + ".");
            }
            for (int i = 0; i < selected.Count; i++)
            {
                context.Engine.Cards.Exhaust(selected[i]);
            }
            if (parameters.CountVariable != null)
            {
                context.SetVariable(parameters.CountVariable, selected.Count);
            }
        }
    }

    internal sealed class MoveWithDamageEffect : EffectDefinition<MoveWithDamageParameters>
    {
        public override string Id
        {
            get { return EffectIds.MoveWithDamage; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.MoveWithDamage; }
        }

        protected override void Execute(EffectContext context, MoveWithDamageParameters parameters)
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
            if (parameters.PassThroughUnits)
            {
                traits |= MovementTraits.Ghost;
            }

            int startIndex = context.MovePathCursor;
            int consumed;
            context.Engine.MoveUnitAlongPath(
                context.Actor,
                path,
                startIndex,
                context.Engine.GetMovementStepLimit(parameters.MaxSteps),
                traits,
                out consumed);
            context.MovePathCursor += consumed;
            if (consumed <= 0)
            {
                return;
            }

            int amount = parameters.Amount.EvaluateInt(context);
            if (amount <= 0)
            {
                return;
            }
            for (int i = 0; i < consumed; i++)
            {
                int cellId = path[startIndex + i];
                BattleUnit target = context.Engine.Board.GetUnitAt(cellId);
                if (target == null || !target.IsAlive || target.Id == context.Actor.Id ||
                    target.Team != parameters.TargetTeam)
                {
                    continue;
                }
                context.Engine.Damage.Deal(new DamageSegment
                {
                    Target = target,
                    Source = context.Actor,
                    Amount = amount,
                    Type = parameters.Type,
                    Origin = DamageOrigin.CardEffect,
                    CellId = cellId,
                    Description = context.Definition.Name
                });
                context.RecordTargetDamaged(target);
                if (context.Engine.IsBattleEnded)
                {
                    return;
                }
            }
        }
    }

    internal sealed class RefundTimeRulerEffect : EffectDefinition<RefundTimeRulerParameters>
    {
        public override string Id
        {
            get { return EffectIds.RefundTimeRuler; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.RefundTimeRuler; }
        }

        protected override void Execute(EffectContext context, RefundTimeRulerParameters parameters)
        {
            context.Engine.TimeRuler.Add(parameters.Amount.EvaluateInt(context));
        }
    }

    internal sealed class SetInstanceCostEffect : EffectDefinition<SetInstanceCostParameters>
    {
        public override string Id
        {
            get { return EffectIds.SetInstanceCost; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.SetInstanceCost; }
        }

        protected override void Execute(EffectContext context, SetInstanceCostParameters parameters)
        {
            int cost = parameters.Cost.EvaluateInt(context);
            context.Action.SetInstanceCost(cost);
        }
    }

    internal sealed class SummonUnitEffect : EffectDefinition<SummonUnitParameters>
    {
        public override string Id
        {
            get { return EffectIds.SummonUnit; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.SummonUnit; }
        }

        protected override void Execute(EffectContext context, SummonUnitParameters parameters)
        {
            SummonUnitTemplate template = parameters.Template;
            BattleUnit unit = context.Engine.AddUnit(
                template.Name,
                template.Team,
                template.Kind,
                template.MaxHp,
                template.Shield,
                template.Speed,
                context.CenterCellId,
                template.MovementTraits);
            if (template.DurationRounds > 0)
            {
                unit.RemainingRounds = template.DurationRounds;
            }
            if (template.Taunt)
            {
                context.Engine.AddStatus(
                    unit,
                    "taunt",
                    template.DurationRounds,
                    template.TauntRadius,
                    context.Actor);
            }
            template.OnSummoned(context.Engine, unit);
        }
    }
}
