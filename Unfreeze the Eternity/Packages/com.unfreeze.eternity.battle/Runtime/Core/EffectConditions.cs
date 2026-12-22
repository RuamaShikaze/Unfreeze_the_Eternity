using System;

namespace Unfreeze.Eternity.Battle
{
    /// <summary>
    /// Shared predicate usable as simple resolve/trigger metadata or as the condition of the
    /// higher-order conditional primitive.
    /// </summary>
    public interface IEffectCondition
    {
        string Id { get; }

        bool IsMet(EffectContext context);

        bool IsMet(BattleTriggerContext context);
    }

    internal sealed class TargetHasStatusCondition : IEffectCondition
    {
        public TargetHasStatusCondition(string statusId)
        {
            if (string.IsNullOrWhiteSpace(statusId))
            {
                throw new ArgumentException("Status id must be non-empty.", nameof(statusId));
            }
            StatusId = statusId;
        }

        public string StatusId { get; }

        public string Id
        {
            get { return "target_has_status"; }
        }

        public bool IsMet(EffectContext context)
        {
            return context != null && IsMet(context.TargetUnit);
        }

        public bool IsMet(BattleTriggerContext context)
        {
            return context != null && IsMet(context.TargetUnit);
        }

        private bool IsMet(BattleUnit unit)
        {
            return unit != null && unit.HasStatus(StatusId);
        }

        public override string ToString()
        {
            return "target_has_status:" + StatusId;
        }
    }

    internal sealed class TargetDiedFromThisAttackCondition : IEffectCondition
    {
        public string Id
        {
            get { return "target_died_from_this_attack"; }
        }

        public bool IsMet(EffectContext context)
        {
            return context != null && context.TargetDiedFromThisAttack;
        }

        public bool IsMet(BattleTriggerContext context)
        {
            return false;
        }

        public override string ToString()
        {
            return Id;
        }
    }

    internal sealed class TargetSurvivedThisAttackCondition : IEffectCondition
    {
        public string Id
        {
            get { return "target_survived_this_attack"; }
        }

        public bool IsMet(EffectContext context)
        {
            return context != null && context.TargetSurvivedThisAttack;
        }

        public bool IsMet(BattleTriggerContext context)
        {
            return false;
        }

        public override string ToString()
        {
            return Id;
        }
    }

    internal sealed class TargetSurvivedAndIntentIsAttackCondition : IEffectCondition
    {
        public string Id
        {
            get { return "target_survived_and_intent_is_attack"; }
        }

        public bool IsMet(EffectContext context)
        {
            return context != null &&
                   context.TargetSurvivedThisAttack &&
                   EnemyIntentQueries.HasAttackStep(context.TargetUnit);
        }

        public bool IsMet(BattleTriggerContext context)
        {
            return false;
        }

        public override string ToString()
        {
            return Id;
        }
    }

    public static class EffectConditions
    {
        public static IEffectCondition TargetHasStatus(string statusId)
        {
            return new TargetHasStatusCondition(statusId);
        }

        public static IEffectCondition TargetDiedFromThisAttack { get; } =
            new TargetDiedFromThisAttackCondition();

        public static IEffectCondition TargetSurvivedThisAttack { get; } =
            new TargetSurvivedThisAttackCondition();

        public static IEffectCondition TargetSurvivedAndIntentIsAttack { get; } =
            new TargetSurvivedAndIntentIsAttackCondition();
    }
}
