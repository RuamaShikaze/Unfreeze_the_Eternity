using System;
using System.Collections.Generic;

namespace Unfreeze.Eternity.Battle
{
    /// <summary>
    /// The per-turn action budget ("时尺"). Start-of-turn value = BaseTimeRuler + registered
    /// reset modifiers, clamped to [0, TimeRulerCap]. During the turn effects may add to it up
    /// to the cap; the value is not carried into the next turn.
    /// </summary>
    public sealed class TimeRulerService
    {
        private readonly BattleEngine _engine;
        private readonly List<Func<BattleEngine, int>> _resetModifiers = new List<Func<BattleEngine, int>>();

        internal TimeRulerService(BattleEngine engine)
        {
            _engine = engine;
        }

        public int Current { get; private set; }

        public int Cap
        {
            get { return _engine.Rules.TimeRulerCap; }
        }

        public IReadOnlyList<Func<BattleEngine, int>> ResetModifiers
        {
            get { return _resetModifiers; }
        }

        public void AddResetModifier(Func<BattleEngine, int> modifier)
        {
            if (modifier == null)
            {
                throw new ArgumentNullException(nameof(modifier));
            }
            _resetModifiers.Add(modifier);
        }

        public void ResetForTurn()
        {
            int value = _engine.Rules.BaseTimeRuler;
            for (int i = 0; i < _resetModifiers.Count; i++)
            {
                value += _resetModifiers[i](_engine);
            }
            value = Clamp(value);
            Current = value;
            _engine.Events.Record(BattleEventType.TimeRulerReset, "Time ruler reset to " + value, amount: value, value: value);
        }

        public bool CanAfford(int cost)
        {
            return cost >= 0 && Current >= cost;
        }

        public bool TrySpend(int cost)
        {
            if (!CanAfford(cost))
            {
                return false;
            }
            int before = Current;
            Current -= cost;
            _engine.Events.Record(BattleEventType.TimeRulerChanged, "Time ruler spent " + cost + " (" + before + " -> " + Current + ")",
                amount: -cost, value: Current);
            return true;
        }

        public int Add(int delta)
        {
            int before = Current;
            Current = Clamp(Current + delta);
            if (Current != before)
            {
                _engine.Events.Record(BattleEventType.TimeRulerChanged, "Time ruler changed " + before + " -> " + Current,
                    amount: delta, value: Current);
            }
            return Current;
        }

        public void Set(int value)
        {
            int before = Current;
            Current = Clamp(value);
            if (Current != before)
            {
                _engine.Events.Record(BattleEventType.TimeRulerChanged, "Time ruler set " + before + " -> " + Current,
                    amount: Current - before, value: Current);
            }
        }

        internal void Clear()
        {
            Current = 0;
        }

        private int Clamp(int value)
        {
            int cap = _engine.Rules.TimeRulerCap;
            if (value < 0)
            {
                value = 0;
            }
            if (cap >= 0 && value > cap)
            {
                value = cap;
            }
            return value;
        }
    }
}
