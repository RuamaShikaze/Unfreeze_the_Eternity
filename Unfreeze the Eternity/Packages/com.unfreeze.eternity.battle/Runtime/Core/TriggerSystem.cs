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

        /// <summary>Unit targeted by the action in a CardTargeted event, when present.</summary>
        public BattleUnit TargetUnit { get; internal set; }

        /// <summary>Action that selected the target in a CardTargeted event.</summary>
        public ActionInstance TargetedAction { get; internal set; }

        /// <summary>Target cell of the action in a CardTargeted event, when available.</summary>
        public int TargetCellId { get; internal set; }
    }

    public sealed class BattleTrigger
    {
        internal BattleTrigger(
            long id,
            TriggerType type,
            TriggerLifetime lifetime,
            Action<BattleTriggerContext> callback,
            ActionInstance sourceAction,
            BattleUnit owner,
            int remainingRounds,
            BattleUnit targetUnit,
            string effectId)
        {
            Id = id;
            Type = type;
            Lifetime = lifetime;
            Callback = callback;
            SourceAction = sourceAction;
            Owner = owner;
            RemainingRounds = remainingRounds;
            TargetUnit = targetUnit;
            EffectId = effectId;
        }

        public long Id { get; }

        public TriggerType Type { get; }

        public TriggerLifetime Lifetime { get; }

        public Action<BattleTriggerContext> Callback { get; }

        public ActionInstance SourceAction { get; }

        public BattleUnit Owner { get; }

        /// <summary>
        /// When set, this trigger only hears events whose target is this unit. Used by
        /// target-scoped simple triggers such as the 01013 card-targeted refund.
        /// </summary>
        public BattleUnit TargetUnit { get; }

        /// <summary>The composing effect id, when installed from an EffectUse.</summary>
        public string EffectId { get; }

        /// <summary>Rounds left for a duration-scoped trigger, or -1 for no round expiry.</summary>
        public int RemainingRounds { get; internal set; }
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
            BattleUnit owner = null,
            int remainingRounds = -1,
            BattleUnit targetUnit = null,
            string effectId = null)
        {
            if (callback == null)
            {
                throw new ArgumentNullException(nameof(callback));
            }
            if (remainingRounds < -1)
            {
                throw new ArgumentOutOfRangeException(nameof(remainingRounds), remainingRounds, "Use -1 or a positive round count.");
            }
            var trigger = new BattleTrigger(
                _nextId++, type, lifetime, callback, sourceAction, owner, remainingRounds,
                targetUnit, effectId);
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

        /// <summary>
        /// Removes every trigger installed by <paramref name="sourceAction"/>. Used when an
        /// attached card leaves the attached zone so its equipment triggers stop immediately.
        /// </summary>
        public int RemoveBySource(ActionInstance sourceAction)
        {
            if (sourceAction == null)
            {
                return 0;
            }
            int removed = 0;
            for (int i = _triggers.Count - 1; i >= 0; i--)
            {
                if (_triggers[i].SourceAction == sourceAction)
                {
                    _triggers.RemoveAt(i);
                    removed++;
                }
            }
            return removed;
        }

        /// <summary>Decrements round-scoped triggers once per full round and removes expired ones.</summary>
        internal void TickRoundDurations()
        {
            for (int i = _triggers.Count - 1; i >= 0; i--)
            {
                BattleTrigger trigger = _triggers[i];
                if (trigger.RemainingRounds < 0)
                {
                    continue;
                }
                trigger.RemainingRounds--;
                if (trigger.RemainingRounds <= 0)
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
                if (trigger.TargetUnit != null &&
                    context.TargetUnit != null &&
                    context.TargetUnit.Id != trigger.TargetUnit.Id)
                {
                    continue;
                }
                BattleUnit previousTarget = context.TargetUnit;
                if (trigger.TargetUnit != null && context.TargetUnit == null)
                {
                    context.TargetUnit = trigger.TargetUnit;
                }
                context.Owner = trigger.Owner;
                context.SourceAction = trigger.SourceAction;
                trigger.Callback(context);
                context.TargetUnit = previousTarget;
            }
        }
    }
}
