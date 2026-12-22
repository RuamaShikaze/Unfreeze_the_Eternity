using System;

namespace Unfreeze.Eternity.Battle
{
    /// <summary>
    /// Cost rule carried by an action effect. Rules run before the normal percent/flat
    /// modifiers in <see cref="BattleEngine.CalculateCostAndX"/>.
    /// </summary>
    public interface ICostRuleEffect
    {
        double AdjustBaseCost(BattleEngine engine, ActionInstance card, EffectParameters parameters, double baseCost);

        bool ForcesZeroCost(BattleEngine engine, ActionInstance card, EffectParameters parameters);
    }

    /// <summary>Marker for cards whose discard from hand also resolves their effects.</summary>
    public interface IPlayWhenDiscardedEffect
    {
    }

    /// <summary>
    /// Read-only queries over the locked enemy intent. Step classes are owned by the core and
    /// enemy-ai packages, so the query uses the common runtime step names instead of creating a
    /// dependency from the core onto the enemy-ai package.
    /// </summary>
    public static class EnemyIntentQueries
    {
        public static bool HasMoveStep(BattleUnit unit)
        {
            return HasStep(unit, "move");
        }

        public static bool HasAttackStep(BattleUnit unit)
        {
            return HasStep(unit, "attack");
        }

        private static bool HasStep(BattleUnit unit, string kind)
        {
            if (unit == null || unit.CurrentIntent == null)
            {
                return false;
            }
            var steps = unit.CurrentIntent.Steps;
            for (int i = 0; i < steps.Count; i++)
            {
                IEnemyIntentStep step = steps[i];
                if (step == null)
                {
                    continue;
                }
                string typeName = step.GetType().Name;
                if (typeName.IndexOf(kind, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
