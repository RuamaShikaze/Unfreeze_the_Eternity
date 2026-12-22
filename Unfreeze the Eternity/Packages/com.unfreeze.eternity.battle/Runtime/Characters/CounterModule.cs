using System;
using System.Collections.Generic;
using Unfreeze.Eternity.Battle;

namespace Unfreeze.Eternity.Battle.Characters
{
    /// <summary>
    /// The first character's counter ("逆构") module. It is intentionally independent of the
    /// core: the core only sees a play handler (cards entering the prepared route) and a damage
    /// interception hook (enemy attack segments against the player).
    ///
    /// Rules implemented here:
    /// - Marked cards can only be played by paying their cost into the prepared queue.
    /// - Capacity is the number of cards that can exist in the prepared queue at once
    ///   (initially 1; 三日月-style effects increase it for the battle).
    /// - Preparations are FIFO. On overflow the oldest card loses its mark and goes to discard.
    /// - Untriggered prepared cards are cleared at round end (after the enemy phase), lose their
    ///   mark and go to discard.
    /// - Each enemy-attack damage segment against the player consumes one prepared card (oldest
    ///   first), cancels that segment, resolves the card against the triggering enemy, and then
    ///   discards it without its mark. The play request recorded at preparation (movement path,
    ///   selected cards, etc.) is reused when the card resolves at trigger time.
    /// </summary>
    public sealed class CounterModule : IActionPlayHandler, IDamageInterceptionModule, IRoundEndListener
    {
        public const string CounterTag = BattleTags.CounterPrepared;

        private readonly BattleEngine _engine;
        private readonly List<ActionInstance> _prepared = new List<ActionInstance>();
        private readonly Dictionary<int, ActionPlayRequest> _preparedRequests =
            new Dictionary<int, ActionPlayRequest>();
        private int _capacity;

        public CounterModule(BattleEngine engine, int baseCapacity = 1)
        {
            if (engine == null)
            {
                throw new ArgumentNullException(nameof(engine));
            }
            if (baseCapacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(baseCapacity), baseCapacity, "Capacity must be non-negative.");
            }
            _engine = engine;
            _capacity = baseCapacity;
            _engine.RegisterModule(this);
        }

        /// <summary>Maximum number of cards that can be prepared at once.</summary>
        public int Capacity
        {
            get { return _capacity; }
        }

        /// <summary>Prepared queue, oldest first.</summary>
        public IReadOnlyList<ActionInstance> PreparedCards
        {
            get { return _prepared; }
        }

        public void IncreaseCapacity(int amount)
        {
            if (amount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), amount, "Use a non-negative capacity increase.");
            }
            _capacity += amount;
            _engine.Events.Record(BattleEventType.ModuleEvent,
                "Counter preparation capacity increased to " + _capacity,
                value: _capacity, tag: "counter.capacity");
        }

        /// <summary>
        /// Applies the counter mark to a hand card (见切-style conversion). Cannot be applied to a
        /// card that already has the mark. The mark is removed when the card triggers, is replaced
        /// at capacity, is purged at round end, or is consumed by another effect that calls
        /// <see cref="RemoveCounterMark"/>.
        /// </summary>
        public bool MarkForCounter(ActionInstance card)
        {
            if (card == null)
            {
                throw new ArgumentNullException(nameof(card));
            }
            if (card.Zone != CardZone.Hand || card.HasTag(CounterTag))
            {
                return false;
            }
            card.AddTag(CounterTag);
            _engine.Events.Record(BattleEventType.ModuleEvent,
                "Card " + card.Definition.Name + " marked as counter-prepared",
                cardInstanceId: card.InstanceId, tag: "counter.marked");
            return true;
        }

        public bool IsMarked(ActionInstance card)
        {
            return card != null && card.HasTag(CounterTag);
        }

        public bool RemoveCounterMark(ActionInstance card)
        {
            if (card == null || !card.RemoveTag(CounterTag))
            {
                return false;
            }
            _engine.Events.Record(BattleEventType.ModuleEvent,
                "Counter mark removed from " + card.Definition.Name,
                cardInstanceId: card.InstanceId, tag: "counter.unmarked");
            return true;
        }

        bool IActionPlayHandler.CanHandle(ActionPlayContext context)
        {
            return context != null && context.Card != null && context.Card.HasTag(CounterTag);
        }

        void IActionPlayHandler.Handle(ActionPlayContext context)
        {
            ActionInstance card = context.Card;
            card.LockedX = context.XValue;
            _preparedRequests[card.InstanceId] = CopyRequest(context.Request);
            _engine.Cards.MarkCardPrepared(card);
            _prepared.Add(card);
            _engine.Events.Record(BattleEventType.ModuleEvent,
                "Prepared counter card " + card.Definition.Name,
                cardInstanceId: card.InstanceId, tag: "counter.prepared");
            while (_prepared.Count > _capacity)
            {
                ActionInstance oldest = _prepared[0];
                _prepared.RemoveAt(0);
                _preparedRequests.Remove(oldest.InstanceId);
                oldest.RemoveTag(CounterTag);
                _engine.Cards.Discard(oldest);
                _engine.Events.Record(BattleEventType.ModuleEvent,
                    "Prepared card " + oldest.Definition.Name + " replaced (queue overflow); mark removed and discarded",
                    cardInstanceId: oldest.InstanceId, tag: "counter.replaced");
            }
        }

        bool IDamageInterceptionModule.TryIntercept(DamageInterceptionRequest request)
        {
            if (request == null)
            {
                return false;
            }
            DamageSegment segment = request.Segment;
            if (segment == null || segment.Origin != DamageOrigin.EnemyAttack ||
                segment.Target == null || segment.Target.Kind != UnitKind.Player)
            {
                return false;
            }
            if (_prepared.Count == 0)
            {
                return false;
            }

            ActionInstance card = _prepared[0];
            _prepared.RemoveAt(0);
            ActionPlayRequest playRequest;
            _preparedRequests.TryGetValue(card.InstanceId, out playRequest);
            _preparedRequests.Remove(card.InstanceId);
            card.RemoveTag(CounterTag);
            _engine.Events.Record(BattleEventType.ModuleEvent,
                "Counter card " + card.Definition.Name + " triggered by enemy attack segment " + segment.SegmentId,
                cardInstanceId: card.InstanceId,
                unitId: segment.Target.Id,
                targetUnitId: segment.Source != null ? segment.Source.Id : 0,
                tag: "counter.triggered");
            _engine.ResolvePreparedAction(card, new EffectTriggerInfo(segment.Source, segment), playRequest);
            if (_engine.GainIaiOnCounterActive && !_engine.IsBattleEnded)
            {
                ActionDefinition iai = _engine.ResolveActionDefinition("01015");
                if (iai != null)
                {
                    ActionInstance generated = _engine.Cards.CreateCard(iai);
                    _engine.Cards.PlaceCard(generated, CardZone.Hand, true);
                    _engine.Events.Record(BattleEventType.ModuleEvent,
                        "Counter success generated one 居合",
                        cardInstanceId: generated.InstanceId,
                        tag: "counter.gain_iai");
                }
            }
            return true;
        }

        void IRoundEndListener.OnRoundEnded(BattleEngine engine)
        {
            if (_prepared.Count == 0)
            {
                return;
            }
            var snapshot = new List<ActionInstance>(_prepared);
            _prepared.Clear();
            for (int i = 0; i < snapshot.Count; i++)
            {
                ActionInstance card = snapshot[i];
                _preparedRequests.Remove(card.InstanceId);
                card.RemoveTag(CounterTag);
                engine.Cards.Discard(card);
                engine.Events.Record(BattleEventType.ModuleEvent,
                    "Untriggered prepared card " + card.Definition.Name + " purged at round end; mark removed and discarded",
                    cardInstanceId: card.InstanceId, tag: "counter.purged");
            }
        }

        private static ActionPlayRequest CopyRequest(ActionPlayRequest request)
        {
            request = request ?? new ActionPlayRequest();
            var copy = new ActionPlayRequest
            {
                TargetUnitId = request.TargetUnitId,
                TargetCellId = request.TargetCellId,
                UserData = request.UserData
            };
            if (request.MovePath != null)
            {
                copy.MovePath.AddRange(request.MovePath);
            }
            if (request.SelectedCardIds != null)
            {
                copy.SelectedCardIds.AddRange(request.SelectedCardIds);
            }
            return copy;
        }
    }
}
