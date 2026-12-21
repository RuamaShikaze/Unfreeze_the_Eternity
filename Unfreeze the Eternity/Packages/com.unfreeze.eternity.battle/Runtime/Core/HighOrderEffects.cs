using System;
using System.Collections.Generic;

namespace Unfreeze.Eternity.Battle
{
    internal static class NestedEffectRules
    {
        public static IReadOnlyList<EffectUse> CopyAndValidate(
            IReadOnlyList<EffectUse> effects,
            string parameterName,
            bool nullAsEmpty = false)
        {
            if (effects == null)
            {
                if (nullAsEmpty)
                {
                    return new EffectUse[0];
                }
                throw new ArgumentNullException(parameterName);
            }
            var copy = new EffectUse[effects.Count];
            for (int i = 0; i < effects.Count; i++)
            {
                EffectUse effect = effects[i];
                if (effect == null)
                {
                    throw new ArgumentException("Nested effects must not contain null entries.", parameterName);
                }
                if (effect.Metadata.Timing != EffectTiming.Resolve)
                {
                    throw new NotSupportedException(
                        "Trigger-timed effects cannot be nested inside higher-order effects; " +
                        "put the trigger metadata on the outer effect instead.");
                }
                copy[i] = effect;
            }
            return Array.AsReadOnly(copy);
        }

        public static void Execute(IReadOnlyList<EffectUse> effects, EffectContext context)
        {
            for (int i = 0; i < effects.Count; i++)
            {
                EffectUse effect = effects[i];
                if (effect.Metadata.Timing != EffectTiming.Resolve)
                {
                    throw new BattleRuleException("Trigger-timed effects cannot be nested inside higher-order effects.");
                }
                if (effect.Metadata.Condition != null &&
                    !effect.Metadata.Condition.IsMet(context))
                {
                    continue;
                }
                effect.Definition.Execute(context, effect.Parameters);
                if (context.Engine.IsBattleEnded)
                {
                    break;
                }
            }
        }

        public static void ValidateRuntime(BattleEngine engine, IReadOnlyList<EffectUse> effects)
        {
            for (int i = 0; i < effects.Count; i++)
            {
                effects[i].Definition.ValidateRuntime(engine, effects[i].Parameters);
            }
        }
    }

    public sealed class SequenceEffectParameters : EffectParameters
    {
        public SequenceEffectParameters(IReadOnlyList<EffectUse> steps)
        {
            Steps = NestedEffectRules.CopyAndValidate(steps, nameof(steps));
        }

        public IReadOnlyList<EffectUse> Steps { get; }
    }

    public sealed class ConditionalEffectParameters : EffectParameters
    {
        public ConditionalEffectParameters(
            IEffectCondition condition,
            IReadOnlyList<EffectUse> thenEffects,
            IReadOnlyList<EffectUse> elseEffects = null)
        {
            Condition = condition ?? throw new ArgumentNullException(nameof(condition));
            ThenEffects = NestedEffectRules.CopyAndValidate(thenEffects, nameof(thenEffects));
            ElseEffects = NestedEffectRules.CopyAndValidate(elseEffects, nameof(elseEffects), true);
        }

        public IEffectCondition Condition { get; }

        public IReadOnlyList<EffectUse> ThenEffects { get; }

        public IReadOnlyList<EffectUse> ElseEffects { get; }
    }

    public sealed class RepeatEffectParameters : EffectParameters
    {
        public RepeatEffectParameters(ValueExpression count, IReadOnlyList<EffectUse> body)
        {
            EffectValueRules.RequireNonNegativeConstant(count, nameof(count));
            Count = count;
            Body = NestedEffectRules.CopyAndValidate(body, nameof(body));
        }

        public ValueExpression Count { get; }

        public IReadOnlyList<EffectUse> Body { get; }
    }

    internal sealed class SequenceEffect : EffectDefinition<SequenceEffectParameters>
    {
        public override string Id
        {
            get { return EffectIds.Sequence; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.Sequence; }
        }

        protected override void ValidateRuntime(BattleEngine engine, SequenceEffectParameters parameters)
        {
            NestedEffectRules.ValidateRuntime(engine, parameters.Steps);
        }

        protected override void Execute(EffectContext context, SequenceEffectParameters parameters)
        {
            NestedEffectRules.Execute(parameters.Steps, context);
        }
    }

    internal sealed class ConditionalEffect : EffectDefinition<ConditionalEffectParameters>
    {
        public override string Id
        {
            get { return EffectIds.Conditional; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.Conditional; }
        }

        protected override void ValidateRuntime(BattleEngine engine, ConditionalEffectParameters parameters)
        {
            NestedEffectRules.ValidateRuntime(engine, parameters.ThenEffects);
            NestedEffectRules.ValidateRuntime(engine, parameters.ElseEffects);
        }

        protected override void Execute(EffectContext context, ConditionalEffectParameters parameters)
        {
            IReadOnlyList<EffectUse> branch = parameters.Condition.IsMet(context)
                ? parameters.ThenEffects
                : parameters.ElseEffects;
            NestedEffectRules.Execute(branch, context);
        }
    }

    internal sealed class RepeatEffect : EffectDefinition<RepeatEffectParameters>
    {
        public override string Id
        {
            get { return EffectIds.Repeat; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.Repeat; }
        }

        protected override void ValidateRuntime(BattleEngine engine, RepeatEffectParameters parameters)
        {
            NestedEffectRules.ValidateRuntime(engine, parameters.Body);
        }

        protected override void Execute(EffectContext context, RepeatEffectParameters parameters)
        {
            int count = parameters.Count.EvaluateInt(context);
            for (int i = 0; i < count; i++)
            {
                NestedEffectRules.Execute(parameters.Body, context);
                if (context.Engine.IsBattleEnded)
                {
                    break;
                }
            }
        }
    }
}
