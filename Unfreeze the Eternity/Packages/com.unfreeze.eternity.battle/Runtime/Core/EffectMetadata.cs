using System;

namespace Unfreeze.Eternity.Battle
{
    public enum EffectTiming
    {
        Resolve = 0,
        Trigger = 1
    }

    public enum EffectDurationKind
    {
        Instant = 0,
        Turn = 1,
        Rounds = 2,
        Battle = 3,
        Permanent = 4
    }

    /// <summary>How long a trigger installed by an effect remains active.</summary>
    public sealed class EffectDuration
    {
        private EffectDuration(EffectDurationKind kind, int roundCount)
        {
            Kind = kind;
            RoundCount = roundCount;
        }

        public static EffectDuration Instant { get; } =
            new EffectDuration(EffectDurationKind.Instant, 0);

        public static EffectDuration Turn { get; } =
            new EffectDuration(EffectDurationKind.Turn, 0);

        public static EffectDuration Battle { get; } =
            new EffectDuration(EffectDurationKind.Battle, 0);

        public static EffectDuration Permanent { get; } =
            new EffectDuration(EffectDurationKind.Permanent, 0);

        public static EffectDuration Rounds(int rounds)
        {
            if (rounds <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(rounds), rounds, "Rounds duration must be positive.");
            }
            return new EffectDuration(EffectDurationKind.Rounds, rounds);
        }

        public EffectDurationKind Kind { get; }

        public int RoundCount { get; }

        public override string ToString()
        {
            switch (Kind)
            {
                case EffectDurationKind.Rounds:
                    return "rounds:" + RoundCount;
                case EffectDurationKind.Turn:
                    return "turn";
                case EffectDurationKind.Instant:
                    return "instant";
                case EffectDurationKind.Battle:
                    return "battle";
                default:
                    return "permanent";
            }
        }
    }

    /// <summary>
    /// Declarative execution metadata for one <see cref="EffectUse"/> step. Simple event
    /// triggers, conditions and trigger lifetimes live here; complex control flow lives in
    /// shared higher-order effect primitives instead.
    /// </summary>
    public sealed class EffectMetadata
    {
        private static readonly EffectMetadata DefaultResolve =
            new EffectMetadata(EffectTiming.Resolve, null, null, EffectDuration.Instant);

        private EffectMetadata(
            EffectTiming timing,
            TriggerType? triggerEvent,
            IEffectCondition condition,
            EffectDuration duration)
        {
            Timing = timing;
            TriggerEvent = triggerEvent;
            Condition = condition;
            Duration = duration;
        }

        public EffectTiming Timing { get; }

        public TriggerType? TriggerEvent { get; }

        public IEffectCondition Condition { get; }

        public EffectDuration Duration { get; }

        public static EffectMetadata Resolve(IEffectCondition condition = null)
        {
            return condition == null
                ? DefaultResolve
                : new EffectMetadata(EffectTiming.Resolve, null, condition, EffectDuration.Instant);
        }

        public static EffectMetadata Trigger(
            TriggerType triggerEvent,
            EffectDuration duration,
            IEffectCondition condition = null)
        {
            if (!Enum.IsDefined(typeof(TriggerType), triggerEvent))
            {
                throw new ArgumentOutOfRangeException(nameof(triggerEvent), triggerEvent, "Unknown trigger event.");
            }
            if (duration == null)
            {
                throw new ArgumentNullException(nameof(duration));
            }
            if (duration.Kind == EffectDurationKind.Instant)
            {
                throw new ArgumentException("A trigger cannot have instant duration.", nameof(duration));
            }
            return new EffectMetadata(EffectTiming.Trigger, triggerEvent, condition, duration);
        }

        public override string ToString()
        {
            if (Timing == EffectTiming.Resolve)
            {
                return Condition == null ? "resolve" : "resolve if " + Condition;
            }
            return "trigger " + TriggerEvent + " " + Duration +
                   (Condition == null ? string.Empty : " if " + Condition);
        }
    }
}
