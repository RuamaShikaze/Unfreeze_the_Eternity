using System;
using System.Collections.Generic;
using Unfreeze.Eternity.Battle;

namespace Unfreeze.Eternity.Battle.Characters
{
    /// <summary>Parameters for choosing one hand card to mark as counter-prepared.</summary>
    public sealed class MarkCounterParameters : EffectParameters
    {
        public MarkCounterParameters(bool autoSelectIfNone = true)
        {
            AutoSelectIfNone = autoSelectIfNone;
        }

        /// <summary>
        /// When true, falls back to the first legal hand card if the play request selected none.
        /// </summary>
        public bool AutoSelectIfNone { get; }
    }

    /// <summary>
    /// Parameters for permanently increasing the counter preparation queue capacity in this battle.
    /// </summary>
    public sealed class CounterCapacityParameters : EffectParameters
    {
        public CounterCapacityParameters(int amount)
            : this(ValueExpression.Constant(amount))
        {
        }

        public CounterCapacityParameters(ValueExpression amount)
        {
            if (amount == null)
            {
                throw new ArgumentNullException(nameof(amount));
            }
            double constant;
            if (amount.TryGetConstant(out constant) && constant < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), constant, "amount must be non-negative.");
            }
            Amount = amount;
        }

        public ValueExpression Amount { get; }
    }

    internal sealed class IncreaseCounterCapacityEffect : EffectDefinition<CounterCapacityParameters>
    {
        public override string Id
        {
            get { return EffectIds.IncreaseCounterCapacity; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.IncreaseCounterCapacity; }
        }

        protected override void Execute(EffectContext context, CounterCapacityParameters parameters)
        {
            int amount = parameters.Amount.EvaluateInt(context);
            if (amount < 0)
            {
                throw new BattleRuleException("Counter capacity increase must be non-negative.");
            }
            if (amount == 0)
            {
                return;
            }
            CounterModule module = context.Engine.GetModule<CounterModule>();
            if (module == null)
            {
                return;
            }
            module.IncreaseCapacity(amount);
        }
    }

    /// <summary>
    /// Reusable "见切" conversion primitive: marks one selected hand card as counter-prepared,
    /// excluding the resolving card itself and cards that already carry the counter mark.
    /// </summary>
    internal sealed class MarkCounterEffect :
        EffectDefinition<MarkCounterParameters>,
        IHandSelectionEffect
    {
        public override string Id
        {
            get { return EffectIds.MarkCounter; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.MarkCounter; }
        }

        public ActionHandSelectionRequirement GetHandSelectionRequirement(EffectParameters parameters)
        {
            MarkCounterParameters typed = parameters as MarkCounterParameters;
            if (typed == null)
            {
                throw new ArgumentException("Expected MarkCounterParameters.", nameof(parameters));
            }
            return new ActionHandSelectionRequirement(true, 0, 1);
        }

        protected override void Execute(EffectContext context, MarkCounterParameters parameters)
        {
            CounterModule module = context.Engine.GetModule<CounterModule>();
            if (module == null)
            {
                return;
            }

            ActionInstance chosen = null;
            List<int> selected = context.Request.SelectedCardIds;
            if (selected != null && selected.Count > 0)
            {
                for (int i = 0; i < selected.Count && chosen == null; i++)
                {
                    ActionInstance candidate;
                    if (IsEligible(context, module, selected[i], out candidate))
                    {
                        chosen = candidate;
                    }
                }
            }

            if (chosen == null && parameters.AutoSelectIfNone)
            {
                IReadOnlyList<ActionInstance> hand = context.Engine.Cards.Hand;
                for (int i = 0; i < hand.Count; i++)
                {
                    ActionInstance candidate = hand[i];
                    if (candidate.InstanceId != context.Action.InstanceId && !module.IsMarked(candidate))
                    {
                        chosen = candidate;
                        break;
                    }
                }
            }

            if (chosen != null)
            {
                module.MarkForCounter(chosen);
            }
        }

        private static bool IsEligible(
            EffectContext context,
            CounterModule module,
            int instanceId,
            out ActionInstance candidate)
        {
            if (context.Engine.Cards.TryGetCard(instanceId, out candidate) &&
                candidate.Zone == CardZone.Hand &&
                candidate.InstanceId != context.Action.InstanceId &&
                !module.IsMarked(candidate))
            {
                return true;
            }
            candidate = null;
            return false;
        }
    }

    /// <summary>Character-specific effect primitives. Added explicitly by the content composition root.</summary>
    public static class CounterEffects
    {
        public static IEffectDefinition MarkCounter { get; }
        public static IEffectDefinition IncreaseCapacity { get; }

        public static IReadOnlyList<IEffectDefinition> All { get; }

        static CounterEffects()
        {
            MarkCounter = new MarkCounterEffect();
            IncreaseCapacity = new IncreaseCounterCapacityEffect();
            All = Array.AsReadOnly(new[] { MarkCounter, IncreaseCapacity });
        }
    }
}
