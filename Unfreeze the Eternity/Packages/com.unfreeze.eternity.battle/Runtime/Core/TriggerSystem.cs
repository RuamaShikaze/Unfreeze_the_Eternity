using System;
using System.Collections.Generic;

namespace Unfreeze.Eternity.Battle
{
    public sealed class BattleTriggerContext
    {
        internal BattleTriggerContext(BattleEngine engine, TriggerType type)
        {
            Engine = engine;
            Type = type;
            TurnNumber = engine.TurnNumber;
        }

        public BattleEngine Engine { get; }

        public TriggerType Type { get; }

        public int TurnNumber { get; }

        public BattleUnit Owner { get; internal set; }

        public ActionInstance SourceAction { get; internal set; }

        public ActionInstance PlayedAction { get; internal set; }

        public BattleUnit PlayedBy { get; internal set; }

        public BattleUnit DeadUnit { get; internal set; }
    }

    public sealed class BattleTrigger
    {
        internal BattleTrigger(
            long id,
            TriggerType type,
            TriggerLifetime lifetime,
            Action<BattleTriggerContext> callback,
            ActionInstance sourceAction,
            BattleUnit owner)
        {
            Id = id;
            Type = type;
            Lifetime = lifetime;
            Callback = callback;
            SourceAction = sourceAction;
            Owner = owner;
        }

        public long Id { get; }

        public TriggerType Type { get; }

        public TriggerLifetime Lifetime { get; }

        public Action<BattleTriggerContext> Callback { get; }

        public ActionInstance SourceAction { get; }

        public BattleUnit Owner { get; }
    }

    /// <summary>
    /// Ordered trigger registry. Callbacks added while an event is being dispatched do not fire
    /// for that same event; callers capture a snapshot before resolving a card so an action's own
    /// newly installed trigger never counts itself.
    /// </summary>
    public sealed class TriggerRegistry
    {
        private readonly BattleEngine _engine;
        private readonly List<BattleTrigger> _triggers = new List<BattleTrigger>();
        private long _nextId = 1;

        internal TriggerRegistry(BattleEngine engine)
        {
            _engine = engine;
        }

        public IReadOnlyList<BattleTrigger> Triggers
        {
            get { return _triggers; }
        }

        public BattleTrigger Add(
            TriggerType type,
            TriggerLifetime lifetime,
            Action<BattleTriggerContext> callback,
            ActionInstance sourceAction = null,
            BattleUnit owner = null)
        {
            if (callback == null)
            {
                throw new ArgumentNullException(nameof(callback));
            }
            var trigger = new BattleTrigger(_nextId++, type, lifetime, callback, sourceAction, owner);
            _triggers.Add(trigger);
            return trigger;
        }

        public bool Remove(BattleTrigger trigger)
        {
            return trigger != null && _triggers.Remove(trigger);
        }

        public void RemoveLifetime(TriggerLifetime lifetime)
        {
            for (int i = _triggers.Count - 1; i >= 0; i--)
            {
                if (_triggers[i].Lifetime == lifetime)
                {
                    _triggers.RemoveAt(i);
                }
            }
        }

        internal List<BattleTrigger> Snapshot(TriggerType type)
        {
            var snapshot = new List<BattleTrigger>();
            for (int i = 0; i < _triggers.Count; i++)
            {
                if (_triggers[i].Type == type)
                {
                    snapshot.Add(_triggers[i]);
                }
            }
            return snapshot;
        }

        internal void Fire(TriggerType type, BattleTriggerContext context)
        {
            FireSnapshot(Snapshot(type), context);
        }

        internal void FireSnapshot(List<BattleTrigger> snapshot, BattleTriggerContext context)
        {
            if (snapshot == null || context == null)
            {
                return;
            }
            for (int i = 0; i < snapshot.Count; i++)
            {
                BattleTrigger trigger = snapshot[i];
                if (!_triggers.Contains(trigger))
                {
                    continue;
                }
                context.Owner = trigger.Owner;
                context.SourceAction = trigger.SourceAction;
                trigger.Callback(context);
            }
        }
    }
}
