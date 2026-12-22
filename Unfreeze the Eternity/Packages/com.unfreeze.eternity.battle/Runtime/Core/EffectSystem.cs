using System;
using System.Collections.Generic;
using Unfreeze.Eternity.Map;
using Unfreeze.Eternity.Map.Queries;
using Unfreeze.Eternity.Map.Regions;

namespace Unfreeze.Eternity.Battle
{
    /// <summary>Context passed to a prepared card that is being resolved by an enemy attack.</summary>
    public sealed class EffectTriggerInfo
    {
        public EffectTriggerInfo(BattleUnit triggeringUnit, DamageSegment triggeringSegment)
        {
            TriggeringUnit = triggeringUnit;
            TriggeringSegment = triggeringSegment;
        }

        public BattleUnit TriggeringUnit { get; }

        public DamageSegment TriggeringSegment { get; }
    }

    /// <summary>
    /// Per-resolution state. Card-design code writes custom effect instructions against this
    /// context; the context provides the engine, chosen target/center, X value, trigger source
    /// and an optional override of the card's final disposition.
    /// </summary>
    public sealed class EffectContext
    {
        private int _cachedAreaCenter = int.MinValue;
        private RegionDefinition _cachedAreaRegion;
        private List<RegionPlacement> _cachedArea;
        private readonly Dictionary<string, double> _variables =
            new Dictionary<string, double>(StringComparer.Ordinal);

        internal EffectContext(
            BattleEngine engine,
            ActionInstance action,
            ActionPlayRequest request,
            BattleUnit actor,
            BattleUnit targetUnit,
            int centerCellId,
            double xValue,
            int playedCardsBeforeThisCard,
            EffectTriggerInfo triggerInfo)
        {
            Engine = engine ?? throw new ArgumentNullException(nameof(engine));
            Action = action ?? throw new ArgumentNullException(nameof(action));
            Request = request ?? new ActionPlayRequest();
            Actor = actor;
            ActorOriginCellId = actor != null ? actor.CellId : 0;
            TargetUnit = targetUnit;
            CenterCellId = centerCellId;
            X = xValue;
            PlayedCardsBeforeThisCard = playedCardsBeforeThisCard;
            TriggerInfo = triggerInfo;
        }

        public BattleEngine Engine { get; }

        public ActionInstance Action { get; }

        public ActionDefinition Definition
        {
            get { return Action.Definition; }
        }

        public ActionPlayRequest Request { get; }

        public BattleUnit Actor { get; }

        /// <summary>Cell occupied by the actor when this resolution started.</summary>
        public int ActorOriginCellId { get; }

        /// <summary>Single enemy target, or null for Self / Cell targeting.</summary>
        public BattleUnit TargetUnit { get; }

        /// <summary>Chosen effect center cell; for triggered prepared cards, the triggering enemy's cell.</summary>
        public int CenterCellId { get; }

        /// <summary>X cost locked at payment/preparation; 0 for fixed-cost actions.</summary>
        public double X { get; }

        /// <summary>Number of cards already counted as played before this card was counted.</summary>
        public int PlayedCardsBeforeThisCard { get; }

        public EffectTriggerInfo TriggerInfo { get; }

        /// <summary>
        /// True when a damage effect in this resolution has hit this resolution's action target.
        /// Used by conditional effects such as on-kill / on-no-kill branches.
        /// </summary>
        public bool TargetWasDamagedThisAttack { get; private set; }

        public bool TargetDiedFromThisAttack
        {
            get
            {
                return TargetWasDamagedThisAttack && TargetUnit != null && !TargetUnit.IsAlive;
            }
        }

        public bool TargetSurvivedThisAttack
        {
            get
            {
                return TargetWasDamagedThisAttack && TargetUnit != null && TargetUnit.IsAlive;
            }
        }

        /// <summary>Records that this resolution's action target has been hit by a damage effect.</summary>
        public void RecordTargetDamaged(BattleUnit target)
        {
            if (target != null && TargetUnit != null && target.Id == TargetUnit.Id)
            {
                TargetWasDamagedThisAttack = true;
            }
        }

        /// <summary>
        /// Stores a step-scoped variable for later effects in the same resolution (for example
        /// "x" bound to the number of cards exhausted by the previous step).
        /// </summary>
        public void SetVariable(string name, double value)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("Variable name must be non-empty.", nameof(name));
            }
            if (EffectValueVariables.IsBuiltIn(name))
            {
                throw new ArgumentException(
                    "Variable '" + name + "' is reserved for a built-in effect value.",
                    nameof(name));
            }
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Variable value must be finite.");
            }
            _variables[name] = value;
        }

        public bool TryGetVariable(string name, out double value)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                value = 0;
                return false;
            }
            return _variables.TryGetValue(name, out value);
        }

        public double GetVariable(string name)
        {
            double value;
            if (!TryGetVariable(name, out value))
            {
                throw new BattleRuleException("Unknown effect variable '" + name + "'.");
            }
            return value;
        }

        public int MovePathCursor { get; set; }

        public CardDisposition? DispositionOverride { get; private set; }

        public void SetDisposition(CardDisposition disposition)
        {
            DispositionOverride = disposition;
        }

        /// <summary>
        /// Resolves the action's own area template at the chosen center. The area's obstacle
        /// filter is applied with the actor's cell as the filter origin when both are on the
        /// same plane. Results are cached per center/template within this resolution.
        /// </summary>
        public IReadOnlyList<RegionPlacement> GetAreaCells()
        {
            if (Definition.Area == null)
            {
                throw new BattleRuleException("Action '" + Definition.Name + "' has no area template.");
            }
            return GetAreaCells(CenterCellId, Definition.Area);
        }

        public IReadOnlyList<RegionPlacement> GetAreaCells(int centerCellId, RegionDefinition regionOverride = null)
        {
            RegionDefinition region = regionOverride ?? Definition.Area;
            if (region == null)
            {
                throw new BattleRuleException("No area template is available for action '" + Definition.Name + "'.");
            }
            if (_cachedArea != null && _cachedAreaCenter == centerCellId && ReferenceEquals(_cachedAreaRegion, region))
            {
                return _cachedArea;
            }

            int? filterOriginCellId = null;
            HexCell centerCell;
            HexCell actorCell;
            if (Actor != null &&
                Engine.Map.TryGetCell(centerCellId, out centerCell) &&
                Engine.Map.TryGetCell(Actor.CellId, out actorCell) &&
                centerCell.Plane == actorCell.Plane)
            {
                filterOriginCellId = actorCell.Id;
            }

            RegionPlacementResult placed = RegionPlacementQuery.Resolve(
                Engine.Map,
                region,
                centerCellId,
                filterOverride: null,
                filterOriginCellId: filterOriginCellId,
                includeNonPlayable: false);
            _cachedAreaCenter = centerCellId;
            _cachedAreaRegion = region;
            _cachedArea = new List<RegionPlacement>(placed.EffectiveCells);
            return _cachedArea;
        }
    }

    /// <summary>
    /// Low-level compatibility extension point for custom code-driven effects. Content cards
    /// should compose shared <see cref="IEffectDefinition"/> primitives via
    /// <see cref="ActionDefinition.AddEffect(IEffectDefinition, EffectParameters)"/> instead.
    /// </summary>
    public interface IEffectInstruction
    {
        void Execute(EffectContext context);
    }

    /// <summary>Legacy convenience adapter for custom effect timing written in code.</summary>
    public sealed class DelegateInstruction : IEffectInstruction
    {
        private readonly Action<EffectContext> _callback;

        public DelegateInstruction(Action<EffectContext> callback)
        {
            _callback = callback ?? throw new ArgumentNullException(nameof(callback));
        }

        public void Execute(EffectContext context)
        {
            _callback(context);
        }
    }

    /// <summary>Deals one damage segment to the action's single target.</summary>
    public sealed class DamageTargetInstruction : IEffectInstruction
    {
        private readonly Func<EffectContext, int> _amountProvider;

        public DamageTargetInstruction(int amount, DamageType type)
            : this(context => amount, type)
        {
        }

        public DamageTargetInstruction(Func<EffectContext, int> amountProvider, DamageType type)
        {
            _amountProvider = amountProvider ?? throw new ArgumentNullException(nameof(amountProvider));
            Type = type;
        }

        public DamageType Type { get; }

        public void Execute(EffectContext context)
        {
            BattleUnit target = context.TargetUnit;
            if (target == null || !target.IsAlive || context.Actor == null)
            {
                return;
            }
            int amount = _amountProvider(context);
            if (amount <= 0)
            {
                return;
            }
            context.Engine.Damage.Deal(new DamageSegment
            {
                Target = target,
                Source = context.Actor,
                Amount = amount,
                Type = Type,
                Origin = DamageOrigin.CardEffect,
                Description = context.Definition.Name
            });
        }
    }

    /// <summary>
    /// One damage segment per enemy unit standing in the action's area template. Targets are
    /// processed in the region's stable coordinate order; each target is hit at most once.
    /// </summary>
    public sealed class DamageAreaInstruction : IEffectInstruction
    {
        private readonly Func<EffectContext, int> _amountProvider;

        public DamageAreaInstruction(int amount, DamageType type, Team? targetTeam = Team.Enemy)
            : this(context => amount, type, targetTeam, null)
        {
        }

        public DamageAreaInstruction(
            Func<EffectContext, int> amountProvider,
            DamageType type,
            Team? targetTeam = Team.Enemy,
            Func<EffectContext, int> centerProvider = null)
        {
            _amountProvider = amountProvider ?? throw new ArgumentNullException(nameof(amountProvider));
            Type = type;
            TargetTeam = targetTeam;
            CenterProvider = centerProvider;
        }

        public DamageType Type { get; }

        public Team? TargetTeam { get; }

        public Func<EffectContext, int> CenterProvider { get; }

        public RegionDefinition RegionOverride { get; set; }

        public void Execute(EffectContext context)
        {
            if (context.Actor == null)
            {
                return;
            }
            int amount = _amountProvider(context);
            if (amount <= 0)
            {
                return;
            }
            int center = CenterProvider != null ? CenterProvider(context) : context.CenterCellId;
            IReadOnlyList<RegionPlacement> placements = context.GetAreaCells(center, RegionOverride);
            var hit = new HashSet<int>();
            for (int i = 0; i < placements.Count; i++)
            {
                BattleUnit unit = context.Engine.Board.GetUnitAt(placements[i].MapCellId);
                if (unit == null || !unit.IsAlive)
                {
                    continue;
                }
                if (TargetTeam.HasValue && unit.Team != TargetTeam.Value)
                {
                    continue;
                }
                if (!hit.Add(unit.Id))
                {
                    continue;
                }
                context.Engine.Damage.Deal(new DamageSegment
                {
                    Target = unit,
                    Source = context.Actor,
                    Amount = amount,
                    Type = Type,
                    Origin = DamageOrigin.CardEffect,
                    Description = context.Definition.Name
                });
                if (context.Engine.IsBattleEnded)
                {
                    return;
                }
            }
        }
    }

    public sealed class DrawCardsInstruction : IEffectInstruction
    {
        private readonly Func<EffectContext, int> _countProvider;

        public DrawCardsInstruction(int count) : this(context => count)
        {
        }

        public DrawCardsInstruction(Func<EffectContext, int> countProvider)
        {
            _countProvider = countProvider ?? throw new ArgumentNullException(nameof(countProvider));
        }

        public void Execute(EffectContext context)
        {
            int count = _countProvider(context);
            if (count > 0)
            {
                context.Engine.Cards.Draw(count);
            }
        }
    }

    public sealed class DiscardAllHandInstruction : IEffectInstruction
    {
        public void Execute(EffectContext context)
        {
            context.Engine.Cards.DiscardAllHand();
        }
    }

    public sealed class GainTimeRulerInstruction : IEffectInstruction
    {
        private readonly Func<EffectContext, int> _amountProvider;

        public GainTimeRulerInstruction(int amount) : this(context => amount)
        {
        }

        public GainTimeRulerInstruction(Func<EffectContext, int> amountProvider)
        {
            _amountProvider = amountProvider ?? throw new ArgumentNullException(nameof(amountProvider));
        }

        public void Execute(EffectContext context)
        {
            context.Engine.TimeRuler.Add(_amountProvider(context));
        }
    }

    public sealed class AddCostModifierInstruction : IEffectInstruction
    {
        public AddCostModifierInstruction(CostModifierKind kind, int value, string source = null)
        {
            Kind = kind;
            Value = value;
            Source = source;
        }

        public CostModifierKind Kind { get; }

        public int Value { get; }

        public string Source { get; }

        public void Execute(EffectContext context)
        {
            context.Engine.TurnState.AddCostModifier(Kind, Value, Source ?? context.Definition.Name);
        }
    }

    public sealed class BlockDrawInstruction : IEffectInstruction
    {
        public void Execute(EffectContext context)
        {
            context.Engine.TurnState.BlockDraw();
        }
    }

    public sealed class SetDispositionInstruction : IEffectInstruction
    {
        public SetDispositionInstruction(CardDisposition disposition)
        {
            Disposition = disposition;
        }

        public CardDisposition Disposition { get; }

        public void Execute(EffectContext context)
        {
            context.SetDisposition(Disposition);
        }
    }

    /// <summary>
    /// Consumes cells from <see cref="ActionPlayRequest.MovePath"/> (up to MaxSteps) and moves
    /// the actor. The action's <see cref="ActionDefinition.MovementTraits"/> (for example Ghost)
    /// are OR-ed with <paramref name="extraTraits"/>.
    /// </summary>
    public sealed class MovePathInstruction : IEffectInstruction
    {
        public MovePathInstruction(int maxSteps, MovementTraits extraTraits = MovementTraits.None)
        {
            if (maxSteps < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxSteps), maxSteps, "maxSteps must be non-negative.");
            }
            MaxSteps = maxSteps;
            ExtraTraits = extraTraits;
        }

        public int MaxSteps { get; }

        public MovementTraits ExtraTraits { get; }

        public void Execute(EffectContext context)
        {
            if (context.Actor == null || !context.Actor.IsAlive || MaxSteps == 0)
            {
                return;
            }
            List<int> path = context.Request.MovePath;
            if (path == null || path.Count == 0)
            {
                return;
            }
            MovementTraits traits = context.Definition.MovementTraits | ExtraTraits;
            int consumed;
            context.Engine.MoveUnitAlongPath(
                context.Actor,
                path,
                context.MovePathCursor,
                context.Engine.GetMovementStepLimit(MaxSteps),
                traits,
                out consumed);
            context.MovePathCursor += consumed;
        }
    }

    /// <summary>Teleports the actor to a chosen landing cell (in-bounds, passable, unoccupied).</summary>
    public sealed class TeleportInstruction : IEffectInstruction
    {
        private readonly Func<EffectContext, int?> _cellProvider;

        public TeleportInstruction(int cellId) : this(context => (int?)cellId)
        {
        }

        public TeleportInstruction(Func<EffectContext, int?> cellProvider)
        {
            _cellProvider = cellProvider ?? throw new ArgumentNullException(nameof(cellProvider));
        }

        public void Execute(EffectContext context)
        {
            if (context.Actor == null || !context.Actor.IsAlive)
            {
                return;
            }
            int? cellId = _cellProvider(context);
            if (!cellId.HasValue)
            {
                return;
            }
            string error;
            if (!context.Engine.TryTeleportUnit(context.Actor, cellId.Value, out error))
            {
                context.Engine.Events.Record(BattleEventType.MovementRejected, error,
                    unitId: context.Actor.Id, cellId: cellId.Value);
            }
        }
    }

    public sealed class ApplyStatusInstruction : IEffectInstruction
    {
        public ApplyStatusInstruction(
            string statusId,
            int durationRounds,
            StatusTargetKind target = StatusTargetKind.TargetUnit,
            int stacks = 1)
        {
            if (string.IsNullOrWhiteSpace(statusId))
            {
                throw new ArgumentException("Status id must be non-empty.", nameof(statusId));
            }
            if (durationRounds == 0 || durationRounds < -1)
            {
                throw new ArgumentOutOfRangeException(nameof(durationRounds), durationRounds, "Use -1 for permanent or a positive number of rounds.");
            }
            if (stacks <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(stacks), stacks, "Stacks must be positive.");
            }
            StatusId = statusId;
            DurationRounds = durationRounds;
            Target = target;
            Stacks = stacks;
        }

        public string StatusId { get; }

        public int DurationRounds { get; }

        public StatusTargetKind Target { get; }

        public int Stacks { get; }

        public void Execute(EffectContext context)
        {
            BattleUnit target = Target == StatusTargetKind.Actor ? context.Actor : context.TargetUnit;
            if (target == null || !target.IsAlive)
            {
                return;
            }
            context.Engine.AddStatus(target, StatusId, DurationRounds, Stacks, context.Actor);
        }
    }

    public sealed class GenerateCardsInstruction : IEffectInstruction
    {
        public GenerateCardsInstruction(ActionDefinition definition, int count, CardZone destination = CardZone.Hand)
        {
            Definition = definition ?? throw new ArgumentNullException(nameof(definition));
            if (count < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(count), count, "count must be non-negative.");
            }
            Count = count;
            Destination = destination;
        }

        public ActionDefinition Definition { get; }

        public int Count { get; }

        public CardZone Destination { get; }

        public void Execute(EffectContext context)
        {
            for (int i = 0; i < Count; i++)
            {
                ActionInstance card = context.Engine.Cards.CreateCard(Definition);
                context.Engine.Cards.PlaceCard(card, Destination, true);
            }
        }
    }
}
