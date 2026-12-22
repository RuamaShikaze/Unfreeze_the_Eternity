using System;
using System.Collections.Generic;
using Unfreeze.Eternity.Map;
using Unfreeze.Eternity.Map.Queries;
using Unfreeze.Eternity.Map.Regions;

namespace Unfreeze.Eternity.Battle
{
    /// <summary>
    /// Facade for one battle. It composes independent services:
    /// board/occupancy, piles, time ruler, damage resolver, triggers, action resolver and the
    /// turn scheduler. Character-specific mechanics (for example counters) register as modules
    /// through the hook interfaces instead of being referenced by this class.
    /// </summary>
    public sealed class BattleEngine
    {
        private readonly List<BattleUnit> _units = new List<BattleUnit>();
        private readonly Dictionary<int, BattleUnit> _unitsById = new Dictionary<int, BattleUnit>();
        private readonly List<object> _modules = new List<object>();
        private readonly List<IActionPlayHandler> _playHandlers = new List<IActionPlayHandler>();
        private readonly List<IDamageInterceptionModule> _interceptionModules = new List<IDamageInterceptionModule>();
        private readonly List<IRoundEndListener> _roundEndListeners = new List<IRoundEndListener>();
        private readonly ActionResolver _actionResolver;
        private readonly TurnScheduler _turnScheduler;
        private readonly EnemyPhaseExecutor _enemyPhaseExecutor;
        private int _nextUnitId = 1;
        private long _nextSegmentId = 1;
        private long _nextAttackId = 1;
        private int _turnNumber;
        private BattlePhase _phase = BattlePhase.NotStarted;
        private BattleOutcome _outcome = BattleOutcome.None;
        private bool _started;
        private int _pendingDiscardCount;
        private ActionInstance _pendingDiscardSource;

        public BattleEngine(HexMap map, BattleRules rules = null, IRandomSource random = null)
        {
            Map = map ?? throw new ArgumentNullException(nameof(map));
            Rules = rules ?? new BattleRules();
            Random = random ?? new SeededRandom(0);
            Board = new BattleBoard(Map);
            Events = new BattleEventLog(this);
            TurnState = new TurnState(this);
            TimeRuler = new TimeRulerService(this);
            Triggers = new TriggerRegistry(this);
            Cards = new CardPileService(this);
            Damage = new DamageResolver(this);
            _actionResolver = new ActionResolver(this);
            _turnScheduler = new TurnScheduler(this);
            _enemyPhaseExecutor = new EnemyPhaseExecutor(this);
        }

        public HexMap Map { get; }

        public BattleRules Rules { get; }

        public IRandomSource Random { get; }

        public BattleBoard Board { get; }

        public BattleEventLog Events { get; }

        public TurnState TurnState { get; }

        public TimeRulerService TimeRuler { get; }

        public TriggerRegistry Triggers { get; }

        public CardPileService Cards { get; }

        public DamageResolver Damage { get; }

        public BattleUnit Player { get; private set; }

        public IReadOnlyList<BattleUnit> Units
        {
            get { return _units; }
        }

        public int TurnNumber
        {
            get { return _turnNumber; }
        }

        public BattlePhase Phase
        {
            get { return _phase; }
        }

        public BattleOutcome Outcome
        {
            get { return _outcome; }
        }

        public bool IsBattleEnded
        {
            get { return _phase == BattlePhase.Ended; }
        }

        public IEnemyIntentPlanner IntentPlanner { get; private set; }

        public IActionDefinitionResolver ActionDefinitionResolver { get; private set; }

        /// <summary>Passive from 二天一流: player damage also deals equal damage of the other type.</summary>
        public bool MirrorDamageActive { get; internal set; }

        /// <summary>Passive from 月影架势: 居合 splashes around its target.</summary>
        public bool IaiSplashActive { get; internal set; }

        /// <summary>Radius of the 月影架势 splash around the primary 居合 target.</summary>
        public int IaiSplashRadius { get; internal set; } = 2;

        /// <summary>Passive from 飞燕: 居合 relocates the player behind its target.</summary>
        public bool IaiBehindTargetActive { get; internal set; }

        /// <summary>Passive from 鹫尾: additive bonus damage for 居合.</summary>
        public int IaiDamageBonus { get; internal set; }

        /// <summary>Passive from 月读: damage during a 逆构 counter resolution is doubled.</summary>
        public bool CounterDamageDoubleActive { get; internal set; }

        /// <summary>Passive from 读切架势: every successful 逆构 counter generates one 居合.</summary>
        public bool GainIaiOnCounterActive { get; internal set; }

        public bool HasPendingDiscard
        {
            get { return _pendingDiscardCount > 0; }
        }

        public int PendingDiscardCount
        {
            get { return _pendingDiscardCount; }
        }

        public ActionInstance PendingDiscardSource
        {
            get { return _pendingDiscardSource; }
        }

        /// <summary>True while ActionResolver is resolving a counter-prepared action.</summary>
        public bool ResolvingPreparedAction { get; internal set; }

        internal IReadOnlyList<IActionPlayHandler> PlayHandlers
        {
            get { return _playHandlers; }
        }

        internal IReadOnlyList<IDamageInterceptionModule> InterceptionModules
        {
            get { return _interceptionModules; }
        }

        // ---------------------------------------------------------------------
        // Setup
        // ---------------------------------------------------------------------

        public BattleUnit AddPlayer(string name, int maxHp, int shield, int cellId)
        {
            return AddUnit(name, Team.Player, UnitKind.Player, maxHp, shield, 0, cellId, MovementTraits.None);
        }

        public BattleUnit AddEnemy(string name, int maxHp, int shield, int speed, int cellId)
        {
            return AddUnit(name, Team.Enemy, UnitKind.Enemy, maxHp, shield, speed, cellId, MovementTraits.None);
        }

        /// <summary>Creates and places a unit. Also usable after StartBattle for summons / decoys.</summary>
        public BattleUnit AddUnit(
            string name,
            Team team,
            UnitKind kind,
            int maxHp,
            int shield,
            int speed,
            int cellId,
            MovementTraits traits = MovementTraits.None)
        {
            if (maxHp <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxHp), maxHp, "Max HP must be positive.");
            }
            if (shield < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(shield), shield, "Shield must be non-negative.");
            }
            if (kind == UnitKind.Player)
            {
                if (team != Team.Player)
                {
                    throw new ArgumentException("A player-kind unit must be on the Player team.", nameof(team));
                }
                if (Player != null)
                {
                    throw new BattleRuleException("A battle can only have one player character.");
                }
            }
            if (kind == UnitKind.Enemy && team != Team.Enemy)
            {
                throw new ArgumentException("An enemy-kind unit must be on the Enemy team.", nameof(team));
            }

            var unit = new BattleUnit(_nextUnitId++, name, team, kind, maxHp, shield, speed, cellId, traits);
            Board.Place(unit, cellId);
            _units.Add(unit);
            _unitsById.Add(unit.Id, unit);
            if (kind == UnitKind.Player)
            {
                Player = unit;
            }
            Events.Record(BattleEventType.UnitSpawned, "Spawned " + unit.Name, unitId: unit.Id, cellId: cellId);
            return unit;
        }

        public bool TryGetUnit(int unitId, out BattleUnit unit)
        {
            return _unitsById.TryGetValue(unitId, out unit);
        }

        public List<BattleUnit> GetAliveEnemies()
        {
            var result = new List<BattleUnit>();
            for (int i = 0; i < _units.Count; i++)
            {
                if (_units[i].Team == Team.Enemy && _units[i].IsAlive)
                {
                    result.Add(_units[i]);
                }
            }
            result.Sort(delegate(BattleUnit a, BattleUnit b) { return a.Id.CompareTo(b.Id); });
            return result;
        }

        public List<BattleUnit> GetAliveUnits()
        {
            var result = new List<BattleUnit>();
            for (int i = 0; i < _units.Count; i++)
            {
                if (_units[i].IsAlive)
                {
                    result.Add(_units[i]);
                }
            }
            return result;
        }

        /// <summary>Registers a character/feature module. Interfaces it implements are discovered automatically.</summary>
        public void RegisterModule(object module)
        {
            if (module == null)
            {
                throw new ArgumentNullException(nameof(module));
            }
            if (_modules.Contains(module))
            {
                return;
            }
            _modules.Add(module);
            var playHandler = module as IActionPlayHandler;
            if (playHandler != null)
            {
                _playHandlers.Add(playHandler);
            }
            var interceptor = module as IDamageInterceptionModule;
            if (interceptor != null)
            {
                _interceptionModules.Add(interceptor);
            }
            var roundEnd = module as IRoundEndListener;
            if (roundEnd != null)
            {
                _roundEndListeners.Add(roundEnd);
            }
        }

        public T GetModule<T>() where T : class
        {
            for (int i = 0; i < _modules.Count; i++)
            {
                var typed = _modules[i] as T;
                if (typed != null)
                {
                    return typed;
                }
            }
            return null;
        }

        public void SetIntentPlanner(IEnemyIntentPlanner planner)
        {
            IntentPlanner = planner;
        }

        public void SetActionDefinitionResolver(IActionDefinitionResolver resolver)
        {
            ActionDefinitionResolver = resolver ?? throw new ArgumentNullException(nameof(resolver));
        }

        /// <summary>
        /// Resolves an action id through the registered content resolver. Failures are explicit so
        /// malformed generated-card references do not silently become a no-op.
        /// </summary>
        public ActionDefinition ResolveActionDefinition(string actionId)
        {
            if (string.IsNullOrEmpty(actionId))
            {
                throw new BattleRuleException("An action definition id is required.");
            }
            if (ActionDefinitionResolver == null)
            {
                throw new BattleRuleException(
                    "No action definition resolver is registered for generated action '" + actionId + "'.");
            }
            ActionDefinition definition;
            if (!ActionDefinitionResolver.TryResolveActionDefinition(actionId, out definition) ||
                definition == null)
            {
                throw new BattleRuleException("Unknown action definition id '" + actionId + "'.");
            }
            return definition;
        }

        // ---------------------------------------------------------------------
        // Battle flow
        // ---------------------------------------------------------------------

        public void StartBattle()
        {
            if (_started)
            {
                throw new BattleRuleException("The battle has already started.");
            }
            if (Player == null)
            {
                throw new BattleRuleException("A player unit is required before starting a battle.");
            }
            if (!Player.IsAlive)
            {
                throw new BattleRuleException("The player unit is not alive.");
            }
            _started = true;
            Events.Record(BattleEventType.BattleStarted, "Battle started");
            BeginPlayerTurnCore();
            EvaluateBattleEnd();
        }

        public void PlayCard(int cardInstanceId, ActionPlayRequest request = null)
        {
            _actionResolver.PlayCard(cardInstanceId, request);
        }

        public void EndPlayerTurn()
        {
            if (!_started)
            {
                throw new BattleRuleException("The battle has not started.");
            }
            if (HasPendingDiscard)
            {
                throw new BattleRuleException("Resolve the pending discard selection before ending the turn.");
            }
            _turnScheduler.EndPlayerTurn();
        }

        /// <summary>External hook for events other than HP loss / enemy elimination ending a battle.</summary>
        public void EndBattle(BattleOutcome outcome, string reason = null)
        {
            if (_phase == BattlePhase.Ended)
            {
                return;
            }
            if (outcome == BattleOutcome.None)
            {
                throw new ArgumentException("A battle outcome is required.", nameof(outcome));
            }
            _phase = BattlePhase.Ended;
            _outcome = outcome;
            Events.Record(BattleEventType.BattleEnded, reason ?? ("Battle ended: " + outcome), value: (int)outcome);
        }

        /// <summary>
        /// Marks a deferred "discard one selected hand card" obligation. The obligation is
        /// resolved through <see cref="ResolvePendingDiscard"/> after the current action or
        /// turn-start trigger returns.
        /// </summary>
        internal void RequestPendingDiscard(int count, ActionInstance source)
        {
            if (count <= 0 || IsBattleEnded)
            {
                return;
            }
            int available = Cards.Hand.Count - (source != null && source.Zone == CardZone.Hand ? 1 : 0);
            if (available <= 0)
            {
                return;
            }
            if (count > available)
            {
                count = available;
            }
            _pendingDiscardCount += count;
            _pendingDiscardSource = source ?? _pendingDiscardSource;
            Events.Record(BattleEventType.ModuleEvent,
                "Deferred discard awaits player selection (" + _pendingDiscardCount + " card(s))",
                cardInstanceId: source != null ? source.InstanceId : 0,
                tag: "discard.pending");
        }

        /// <summary>
        /// Resolves the mandatory deferred discard prompt. The IDs must refer to distinct cards
        /// currently in hand and match the pending count.
        /// </summary>
        public void ResolvePendingDiscard(IReadOnlyList<int> cardIds)
        {
            if (_pendingDiscardCount <= 0)
            {
                throw new BattleRuleException("No deferred discard is pending.");
            }
            if (cardIds == null || cardIds.Count != _pendingDiscardCount)
            {
                throw new BattleRuleException(
                    "Deferred discard requires exactly " + _pendingDiscardCount + " hand card(s).");
            }
            var seen = new HashSet<int>();
            var targets = new List<ActionInstance>(cardIds.Count);
            for (int i = 0; i < cardIds.Count; i++)
            {
                int instanceId = cardIds[i];
                if (!seen.Add(instanceId))
                {
                    throw new BattleRuleException("Deferred discard selected the same card twice.");
                }
                ActionInstance card;
                if (!Cards.TryGetCard(instanceId, out card) || card == null ||
                    card.Zone != CardZone.Hand)
                {
                    throw new BattleRuleException(
                        "Card instance #" + instanceId + " is not in hand.");
                }
                targets.Add(card);
            }
            _pendingDiscardCount = 0;
            _pendingDiscardSource = null;
            for (int i = 0; i < targets.Count; i++)
            {
                Cards.Discard(targets[i]);
            }
        }

        public int GetMovementStepLimit(int baseSteps)
        {
            if (baseSteps <= 0)
            {
                return 0;
            }
            return TurnState.DoubleMovementLimit
                ? baseSteps * 2
                : baseSteps;
        }

        /// <summary>
        /// Resolves effects of a card that was just discarded from hand and has a
        /// "被丢弃视为打出" marker.
        /// </summary>
        internal void ResolveDiscardedCard(ActionInstance card)
        {
            if (card == null || IsBattleEnded)
            {
                return;
            }
            _actionResolver.ResolveDiscardedCard(card);
        }

        /// <summary>
        /// Resolves a card prepared by a character module at trigger time. The optional request
        /// carries choices recorded when the card was prepared (for example its movement path).
        /// </summary>
        public void ResolvePreparedAction(
            ActionInstance card,
            EffectTriggerInfo triggerInfo,
            ActionPlayRequest request = null)
        {
            _actionResolver.ResolvePreparedAction(card, triggerInfo, request);
        }

        internal void BeginPlayerTurnCore()
        {
            if (IsBattleEnded)
            {
                return;
            }
            _turnNumber++;
            SetPhase(BattlePhase.PlayerTurn);
            TurnState.BeginPlayerTurn();
            TimeRuler.ResetForTurn();
            Events.Record(BattleEventType.TurnStarted, "Turn " + _turnNumber + " started");
            Triggers.Fire(TriggerType.TurnStarted, new BattleTriggerContext(this, TriggerType.TurnStarted));
            if (IsBattleEnded)
            {
                return;
            }
            Cards.Draw(Rules.OpeningDraw);
            if (IsBattleEnded)
            {
                return;
            }
            PlanEnemyIntents();
        }

        internal void SetPhase(BattlePhase phase)
        {
            _phase = phase;
        }

        internal void PlanEnemyIntents()
        {
            if (IntentPlanner == null)
            {
                return;
            }
            List<BattleUnit> enemies = GetAliveEnemies();
            for (int i = 0; i < enemies.Count; i++)
            {
                BattleUnit enemy = enemies[i];
                EnemyIntent intent = IntentPlanner.PlanIntent(this, enemy);
                enemy.CurrentIntent = intent;
                Events.Record(BattleEventType.EnemyIntentLocked,
                    "Enemy " + enemy.Name + " locked intent " + (intent != null ? intent.Name : "(none)"),
                    unitId: enemy.Id);
            }
        }

        /// <summary>Locks an intent manually (debug/UI/manual test driver). Planners overwrite it next turn.</summary>
        public void SetEnemyIntent(int enemyId, EnemyIntent intent)
        {
            BattleUnit enemy;
            if (!_unitsById.TryGetValue(enemyId, out enemy))
            {
                throw new BattleRuleException("Unit #" + enemyId + " does not exist.");
            }
            if (enemy.Team != Team.Enemy)
            {
                throw new BattleRuleException("Unit #" + enemyId + " is not an enemy.");
            }
            enemy.CurrentIntent = intent;
            Events.Record(BattleEventType.EnemyIntentLocked,
                "Enemy " + enemy.Name + " locked intent " + (intent != null ? intent.Name : "(none)"),
                unitId: enemy.Id);
        }

        internal void ExecuteEnemyPhase()
        {
            _enemyPhaseExecutor.Execute();
        }

        internal void ClearEnemyIntents()
        {
            for (int i = 0; i < _units.Count; i++)
            {
                _units[i].CurrentIntent = null;
            }
        }

        internal void NotifyRoundEndModules()
        {
            var listeners = new List<IRoundEndListener>(_roundEndListeners);
            for (int i = 0; i < listeners.Count; i++)
            {
                listeners[i].OnRoundEnded(this);
            }
        }

        // ---------------------------------------------------------------------
        // Time ruler and turn-scoped helpers
        // ---------------------------------------------------------------------

        public int CalculateCost(ActionInstance card)
        {
            int paidCost;
            double xValue;
            CalculateCostAndX(card, out paidCost, out xValue);
            return paidCost;
        }

        /// <summary>
        /// Returns the pre-modification X value for an X-cost action, or 0 for a fixed-cost
        /// action. The value may be fractional.
        /// </summary>
        public double CalculateXValue(ActionInstance card)
        {
            int paidCost;
            double xValue;
            CalculateCostAndX(card, out paidCost, out xValue);
            return xValue;
        }

        /// <summary>
        /// Returns null when <paramref name="card"/> satisfies its action-level play
        /// restriction, otherwise a human-readable reason.
        /// </summary>
        public string GetPlayRestrictionFailure(ActionInstance card)
        {
            if (card == null)
            {
                throw new ArgumentNullException(nameof(card));
            }
            switch (card.Definition.PlayRestriction)
            {
                case PlayRestrictionKind.None:
                    return null;
                case PlayRestrictionKind.DrawPileEmpty:
                    if (Cards.DrawPile.Count > 0)
                    {
                        return "Action '" + card.Definition.Name + "' can only be played when the draw pile is empty.";
                    }
                    return null;
                default:
                    throw new BattleRuleException(
                        "Unknown play restriction " + card.Definition.PlayRestriction + ".");
            }
        }

        internal void CalculateCostAndX(ActionInstance card, out int paidCost, out double xValue)
        {
            if (card == null)
            {
                throw new ArgumentNullException(nameof(card));
            }
            ActionDefinition definition = card.Definition;
            bool setZero = false;
            int percent = 0;
            int flat = 0;
            IReadOnlyList<CostModifier> modifiers = TurnState.CostModifiers;
            for (int i = 0; i < modifiers.Count; i++)
            {
                CostModifier modifier = modifiers[i];
                switch (modifier.Kind)
                {
                    case CostModifierKind.Percent:
                        percent += modifier.Value;
                        break;
                    case CostModifierKind.Flat:
                        flat += modifier.Value;
                        break;
                    case CostModifierKind.SetToZero:
                        setZero = true;
                        break;
                }
            }

            if (setZero)
            {
                paidCost = 0;
                xValue = 0;
                return;
            }

            if (definition.CostKind == CardCostKind.X)
            {
                // X is the pre-modification amount. X-cost actions normally pay all
                // remaining time, so pick the pre-modification X that makes the
                // modified cost equal to the current ruler. X itself stays fractional.
                double multiplier = (100.0 + percent) / 100.0;
                if (multiplier <= 0)
                {
                    paidCost = 0;
                    xValue = 0;
                    return;
                }
                double preModificationX = (TimeRuler.Current - flat) / multiplier;
                if (preModificationX < 0)
                {
                    preModificationX = 0;
                }
                xValue = preModificationX;
                double modifiedCost = preModificationX * multiplier + flat;
                paidCost = FloorCost(modifiedCost);
                return;
            }

            double baseCost = card.InstanceCostOverride ?? definition.BaseCost;
            IReadOnlyList<EffectUse> effects = definition.Effects;
            for (int i = 0; i < effects.Count; i++)
            {
                ICostRuleEffect rule = effects[i].Definition as ICostRuleEffect;
                if (rule == null)
                {
                    continue;
                }
                if (rule.ForcesZeroCost(this, card, effects[i].Parameters))
                {
                    paidCost = 0;
                    xValue = 0;
                    return;
                }
                baseCost = rule.AdjustBaseCost(this, card, effects[i].Parameters, baseCost);
            }
            double modified = baseCost * (100.0 + percent) / 100.0 + flat;
            paidCost = FloorCost(modified);
            xValue = 0;
        }

        private static int FloorCost(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                throw new BattleRuleException("Cost calculation produced a non-finite result.");
            }
            if (value <= 0)
            {
                return 0;
            }
            double floored = Math.Floor(value + 1e-9);
            if (floored > int.MaxValue)
            {
                throw new BattleRuleException("Cost calculation is outside the integer range.");
            }
            return (int)floored;
        }

        public void AddTurnCostModifier(CostModifierKind kind, int value, string source = null)
        {
            TurnState.AddCostModifier(kind, value, source);
        }

        public void BlockDrawThisTurn()
        {
            TurnState.BlockDraw();
        }

        // ---------------------------------------------------------------------
        // Status
        // ---------------------------------------------------------------------

        public void AddStatus(BattleUnit target, string statusId, int durationRounds, int stacks = 1, BattleUnit source = null)
        {
            if (target == null)
            {
                throw new ArgumentNullException(nameof(target));
            }
            if (!target.IsAlive)
            {
                return;
            }
            if (durationRounds == 0 || durationRounds < -1)
            {
                throw new ArgumentOutOfRangeException(nameof(durationRounds), durationRounds, "Use -1 for permanent or a positive number of rounds.");
            }
            if (stacks <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(stacks), stacks, "Stacks must be positive.");
            }
            StatusInstance status = target.AddStatus(statusId, durationRounds, stacks, source);
            Events.Record(BattleEventType.StatusAdded, statusId + " added to " + target.Name,
                unitId: target.Id, targetUnitId: source != null ? source.Id : 0, amount: stacks, value: durationRounds);
        }

        internal void TickStatusDurations()
        {
            for (int i = 0; i < _units.Count; i++)
            {
                BattleUnit unit = _units[i];
                if (!unit.IsAlive)
                {
                    continue;
                }
                var snapshot = new List<StatusInstance>(unit.Statuses);
                for (int statusIndex = 0; statusIndex < snapshot.Count; statusIndex++)
                {
                    StatusInstance status = snapshot[statusIndex];
                    if (status.IsPermanent)
                    {
                        continue;
                    }
                    status.RemainingRounds--;
                    if (status.RemainingRounds <= 0)
                    {
                        unit.RemoveStatus(status);
                        Events.Record(BattleEventType.StatusRemoved, status.StatusId + " expired on " + unit.Name, unitId: unit.Id);
                    }
                }
            }
        }

        /// <summary>
        /// Decrements the remaining duration of temporary summoned units once per full round.
        /// Expired units are removed through the normal unit-death path so events, triggers and
        /// battle-end evaluation remain consistent.
        /// </summary>
        internal void TickTemporaryUnits()
        {
            var snapshot = new List<BattleUnit>(_units);
            for (int i = 0; i < snapshot.Count; i++)
            {
                BattleUnit unit = snapshot[i];
                if (!unit.IsAlive || unit.RemainingRounds < 0)
                {
                    continue;
                }
                unit.RemainingRounds--;
                if (unit.RemainingRounds > 0)
                {
                    continue;
                }
                Events.Record(BattleEventType.ModuleEvent,
                    unit.Name + " expired after its summon duration",
                    unitId: unit.Id,
                    cellId: unit.CellId,
                    tag: "summon.expired");
                unit.Hp = 0;
                HandleUnitDied(unit);
            }
        }

        // ---------------------------------------------------------------------
        // Death and battle end
        // ---------------------------------------------------------------------

        public void EvaluateBattleEnd()
        {
            if (_phase == BattlePhase.Ended || _phase == BattlePhase.NotStarted)
            {
                return;
            }
            if (Player != null && !Player.IsAlive)
            {
                EndBattle(BattleOutcome.PlayerDefeat, "Player defeated");
                return;
            }
            bool anyEnemyAlive = false;
            for (int i = 0; i < _units.Count; i++)
            {
                if (_units[i].Team == Team.Enemy && _units[i].IsAlive)
                {
                    anyEnemyAlive = true;
                    break;
                }
            }
            if (!anyEnemyAlive)
            {
                EndBattle(BattleOutcome.PlayerVictory, "All enemies defeated");
            }
        }

        internal void HandleUnitDied(BattleUnit unit)
        {
            if (unit == null)
            {
                return;
            }
            Board.Remove(unit);
            Events.Record(BattleEventType.UnitDied, unit.Name + " died", unitId: unit.Id, cellId: unit.CellId);
            Triggers.Fire(TriggerType.UnitDied, new BattleTriggerContext(this, TriggerType.UnitDied)
            {
                DeadUnit = unit
            });
            EvaluateBattleEnd();
        }

        // ---------------------------------------------------------------------
        // Movement
        // ---------------------------------------------------------------------

        /// <summary>
        /// Walks along the supplied path cells (up to maxSteps) using the mover's and extra
        /// movement traits. Each intermediate cell must be enterable; the final cell must be
        /// stoppable. For Ghost movement an occupied intermediate cell is allowed, but the move
        /// still ends on the last stoppable cell of the valid prefix. The actor moves atomically
        /// to that final cell. <paramref name="consumed"/> is the number of path cells used.
        /// </summary>
        public int MoveUnitAlongPath(
            BattleUnit unit,
            IReadOnlyList<int> pathCells,
            int startIndex,
            int maxSteps,
            MovementTraits extraTraits,
            out int consumed)
        {
            consumed = 0;
            if (unit == null || !unit.IsAlive || pathCells == null || maxSteps <= 0 || IsBattleEnded)
            {
                return 0;
            }
            if (startIndex < 0)
            {
                startIndex = 0;
            }
            if (startIndex >= pathCells.Count)
            {
                return 0;
            }

            var rules = new BattleTraversalRules(Board, unit, extraTraits);
            int available = Math.Min(maxSteps, pathCells.Count - startIndex);
            int currentCellId = unit.CellId;
            int lastStoppable = 0;
            for (int i = 0; i < available; i++)
            {
                int nextCellId = pathCells[startIndex + i];
                HexCell nextCell;
                if (!Map.TryGetCell(nextCellId, out nextCell))
                {
                    break;
                }
                if (!IsStepEdgeAllowed(currentCellId, nextCellId, rules))
                {
                    break;
                }
                if (!rules.CanEnterCell(Map, nextCell))
                {
                    break;
                }
                if (rules.CanStopOnCell(Map, nextCell))
                {
                    lastStoppable = i + 1;
                }
                currentCellId = nextCellId;
            }

            if (lastStoppable == 0)
            {
                Events.Record(BattleEventType.MovementRejected,
                    "No legal movement along the supplied path for " + unit.Name,
                    unitId: unit.Id, cellId: unit.CellId);
                return 0;
            }

            int destinationCellId = pathCells[startIndex + lastStoppable - 1];
            Board.Move(unit, destinationCellId);
            consumed = lastStoppable;
            Events.Record(BattleEventType.UnitMoved,
                unit.Name + " moved " + lastStoppable + " cell(s) to #" + destinationCellId,
                unitId: unit.Id, cellId: destinationCellId, amount: lastStoppable);
            return lastStoppable;
        }

        public int MoveUnitAlongPath(
            BattleUnit unit,
            IReadOnlyList<int> pathCells,
            int maxSteps,
            MovementTraits extraTraits,
            out int consumed)
        {
            return MoveUnitAlongPath(unit, pathCells, 0, maxSteps, extraTraits, out consumed);
        }

        /// <summary>Instant relocation ("闪现/传送"). Ignores path obstacles; landing must be legal and empty.</summary>
        public bool TryTeleportUnit(BattleUnit unit, int destinationCellId, out string error)
        {
            error = null;
            if (unit == null || !unit.IsAlive)
            {
                error = "Unit is not alive.";
                return false;
            }
            HexCell cell;
            if (!Map.TryGetCell(destinationCellId, out cell))
            {
                error = "Cell #" + destinationCellId + " does not exist (out of bounds).";
                return false;
            }
            if (!cell.IsPlayable)
            {
                error = "Cell #" + destinationCellId + " is not a playable battle cell.";
                return false;
            }
            if (!cell.IsPassable)
            {
                error = "Cell #" + destinationCellId + " is not passable.";
                return false;
            }
            if (Board.IsOccupiedByOther(destinationCellId, unit))
            {
                error = "Cell #" + destinationCellId + " is occupied by unit #" + Board.GetUnitAt(destinationCellId).Id + ".";
                return false;
            }
            Board.Move(unit, destinationCellId);
            Events.Record(BattleEventType.UnitMoved, unit.Name + " teleported to #" + destinationCellId,
                unitId: unit.Id, cellId: destinationCellId);
            return true;
        }

        private bool IsStepEdgeAllowed(int fromCellId, int toCellId, BattleTraversalRules rules)
        {
            HexCell fromCell = Map.GetCell(fromCellId);
            HexCell toCell;
            if (!Map.TryGetCell(toCellId, out toCell))
            {
                return false;
            }
            if (fromCell.Plane == toCell.Plane && fromCell.Coord.DistanceTo(toCell.Coord) == 1)
            {
                return true;
            }
            IReadOnlyList<MapLink> links = Map.GetOutgoingLinks(fromCellId);
            for (int i = 0; i < links.Count; i++)
            {
                MapLink link = links[i];
                int other;
                if (link.TryGetOtherCellId(fromCellId, out other) && other == toCellId &&
                    rules.CanUseLink(Map, link, fromCellId))
                {
                    return true;
                }
            }
            return false;
        }

        // ---------------------------------------------------------------------
        // Enemy execution
        // ---------------------------------------------------------------------

        /// <summary>Enemy movement step: pathfinds from the enemy's current cell and moves along it.</summary>
        public void ExecuteEnemyMove(BattleUnit enemy, int destinationCellId)
        {
            if (enemy == null || !enemy.IsAlive || IsBattleEnded)
            {
                return;
            }
            if (enemy.CellId == destinationCellId)
            {
                return;
            }
            HexCell destination;
            if (!Map.TryGetCell(destinationCellId, out destination))
            {
                Events.Record(BattleEventType.MovementRejected, "Enemy destination cell #" + destinationCellId + " does not exist.", unitId: enemy.Id);
                return;
            }
            var rules = new BattleTraversalRules(Board, enemy, MovementTraits.None);
            PathResult path = PathfindingQuery.FindPath(Map, enemy.CellId, destinationCellId, rules);
            if (!path.Found || path.CellIds.Count <= 1)
            {
                Events.Record(BattleEventType.MovementRejected,
                    "Enemy " + enemy.Name + " cannot reach cell #" + destinationCellId + ".",
                    unitId: enemy.Id, cellId: destinationCellId);
                return;
            }
            int consumed;
            MoveUnitAlongPath(enemy, path.CellIds, 1, path.CellIds.Count - 1, MovementTraits.None, out consumed);
        }

        /// <summary>
        /// Enemy attack step: place the region at the enemy's current cell, then for each cell
        /// and each chronological value in that cell deal one segment to the unit standing there.
        /// Same-team units are skipped when <see cref="BattleRules.EnemyAttacksHitOpponentsOnly"/> is set.
        /// </summary>
        public void ExecuteEnemyAttackStep(BattleUnit enemy, RegionDefinition region, DamageType damageType)
        {
            if (enemy == null)
            {
                throw new ArgumentNullException(nameof(enemy));
            }
            if (region == null)
            {
                throw new ArgumentNullException(nameof(region));
            }
            if (IsBattleEnded)
            {
                return;
            }
            int anchorCellId = enemy.CellId;
            HexCell anchorCell;
            if (!Map.TryGetCell(anchorCellId, out anchorCell))
            {
                return;
            }

            RegionPlacementResult placement = RegionPlacementQuery.Resolve(
                Map,
                region,
                anchorCellId,
                filterOverride: null,
                filterOriginCellId: null,
                includeNonPlayable: false);
            long attackId = _nextAttackId++;
            Events.Record(BattleEventType.EnemyAttack,
                "Enemy " + enemy.Name + " attacks with region " + region.Id,
                unitId: enemy.Id, cellId: anchorCellId, tag: region.Id);

            int segmentIndex = 0;
            IReadOnlyList<RegionPlacement> cells = placement.EffectiveCells;
            for (int cellIndex = 0; cellIndex < cells.Count; cellIndex++)
            {
                if (IsBattleEnded)
                {
                    return;
                }
                RegionPlacement placementCell = cells[cellIndex];
                RegionCellData data = placementCell.Data;
                if (data == null || data.ValueCount == 0)
                {
                    continue;
                }
                for (int valueIndex = 0; valueIndex < data.ValueCount; valueIndex++)
                {
                    if (IsBattleEnded)
                    {
                        return;
                    }
                    double rawValue = data.Values[valueIndex];
                    int amount = rawValue <= 0 ? 0 : (int)Math.Floor(rawValue);
                    if (amount <= 0)
                    {
                        continue;
                    }
                    BattleUnit victim = Board.GetUnitAt(placementCell.MapCellId);
                    if (victim == null || !victim.IsAlive)
                    {
                        continue;
                    }
                    if (Rules.EnemyAttacksHitOpponentsOnly && victim.Team == enemy.Team)
                    {
                        continue;
                    }
                    var segment = new DamageSegment
                    {
                        Target = victim,
                        Source = enemy,
                        Amount = amount,
                        Type = damageType,
                        Origin = DamageOrigin.EnemyAttack,
                        AttackId = attackId,
                        SegmentIndex = segmentIndex++,
                        CellId = placementCell.MapCellId,
                        Description = region.Id
                    };
                    Damage.Deal(segment);
                }
            }
        }

        internal long NextSegmentId()
        {
            return _nextSegmentId++;
        }
    }
}
