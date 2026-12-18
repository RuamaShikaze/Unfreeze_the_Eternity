using System.Collections.Generic;
using Unfreeze.Eternity.Battle;

namespace Unfreeze.Eternity.EnemyAI
{
    internal sealed class RuleRuntimeState
    {
        public int LastUsedTurn = int.MinValue;
        public int UseCount;
    }

    internal sealed class UnitRuntimeState
    {
        public UnitRuntimeState()
        {
            Rules = new Dictionary<int, RuleRuntimeState>();
        }

        public string EnemyId;
        public string LastIntentId;
        public int LastRuleIndex = -1;
        public int AttackDamageBonus;
        /// <summary>Default per-turn shield target. Gained shields accumulate here and are restored each player turn.</summary>
        public int ShieldRefreshValue;
        public Dictionary<int, RuleRuntimeState> Rules { get; }

        public RuleRuntimeState GetRule(int ruleIndex)
        {
            RuleRuntimeState state;
            if (!Rules.TryGetValue(ruleIndex, out state))
            {
                state = new RuleRuntimeState();
                Rules.Add(ruleIndex, state);
            }
            return state;
        }
    }

    internal sealed class EngineRuntimeState
    {
        public EngineRuntimeState()
        {
            Units = new Dictionary<int, UnitRuntimeState>();
        }

        public Dictionary<int, UnitRuntimeState> Units { get; }

        /// <summary>Kept apart from the battle core's own attack ids to avoid accidental overlap.</summary>
        public long NextAttackId = 1000000000L;

        public UnitRuntimeState GetUnit(int unitId)
        {
            UnitRuntimeState state;
            if (!Units.TryGetValue(unitId, out state))
            {
                state = new UnitRuntimeState();
                Units.Add(unitId, state);
            }
            return state;
        }
    }

    internal sealed class EnemyAiRuntime
    {
        private readonly Dictionary<BattleEngine, EngineRuntimeState> _states =
            new Dictionary<BattleEngine, EngineRuntimeState>();

        public EngineRuntimeState GetState(BattleEngine engine)
        {
            EngineRuntimeState state;
            if (!_states.TryGetValue(engine, out state))
            {
                state = new EngineRuntimeState();
                _states.Add(engine, state);
            }
            return state;
        }
    }
}
