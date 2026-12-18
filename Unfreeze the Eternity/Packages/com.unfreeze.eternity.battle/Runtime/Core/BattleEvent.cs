using System;
using System.Collections.Generic;

namespace Unfreeze.Eternity.Battle
{
    public enum BattleEventType
    {
        BattleStarted = 0,
        BattleEnded = 1,
        TurnStarted = 2,
        TurnEnding = 3,
        RoundEnded = 4,
        TimeRulerReset = 5,
        TimeRulerChanged = 6,
        CardCreated = 7,
        CardDrawn = 8,
        DrawStopped = 9,
        DeckShuffled = 10,
        CardPlayed = 11,
        CardResolved = 12,
        CardDiscarded = 13,
        CardExhausted = 14,
        CardAttached = 15,
        CardReturnedToDraw = 16,
        CardGenerated = 17,
        UnitMoved = 18,
        MovementRejected = 19,
        UnitSpawned = 20,
        UnitDied = 21,
        StatusAdded = 22,
        StatusRemoved = 23,
        EnemyIntentLocked = 24,
        EnemyIntentExecuted = 25,
        EnemyPhaseStarted = 26,
        EnemyPhaseEnded = 27,
        EnemyAttack = 28,
        Damage = 29,
        ModuleEvent = 30
    }

    /// <summary>
    /// Flat, UI-friendly record of something that happened in a battle. The log keeps every
    /// event in order and also publishes each record so presentation layers can subscribe.
    /// </summary>
    public sealed class BattleEvent
    {
        public long Sequence { get; internal set; }
        public int Turn { get; internal set; }
        public BattlePhase Phase { get; internal set; }
        public BattleEventType Type { get; internal set; }
        public string Message { get; internal set; }
        public int UnitId { get; internal set; }
        public int TargetUnitId { get; internal set; }
        public int CardInstanceId { get; internal set; }
        public int CellId { get; internal set; }
        public int Amount { get; internal set; }
        public int Value { get; internal set; }
        public string Tag { get; internal set; }

        public override string ToString()
        {
            return "#" + Sequence + " T" + Turn + " [" + Phase + "] " + Type +
                   (string.IsNullOrEmpty(Message) ? string.Empty : ": " + Message);
        }
    }

    public sealed class BattleEventLog
    {
        private readonly BattleEngine _engine;
        private readonly List<BattleEvent> _events = new List<BattleEvent>();
        private long _sequence;

        internal BattleEventLog(BattleEngine engine)
        {
            _engine = engine;
        }

        public IReadOnlyList<BattleEvent> Events
        {
            get { return _events; }
        }

        public event Action<BattleEvent> Published;

        /// <summary>
        /// Appends an event. Modules and effect code may call this for module-specific records;
        /// use <see cref="BattleEventType.ModuleEvent"/> with a <paramref name="tag"/> for those.
        /// </summary>
        public BattleEvent Record(
            BattleEventType type,
            string message = null,
            int unitId = 0,
            int targetUnitId = 0,
            int cardInstanceId = 0,
            int cellId = 0,
            int amount = 0,
            int value = 0,
            string tag = null)
        {
            var record = new BattleEvent
            {
                Sequence = ++_sequence,
                Turn = _engine.TurnNumber,
                Phase = _engine.Phase,
                Type = type,
                Message = message,
                UnitId = unitId,
                TargetUnitId = targetUnitId,
                CardInstanceId = cardInstanceId,
                CellId = cellId,
                Amount = amount,
                Value = value,
                Tag = tag
            };
            _events.Add(record);
            Action<BattleEvent> handler = Published;
            if (handler != null)
            {
                handler(record);
            }
            return record;
        }
    }
}
