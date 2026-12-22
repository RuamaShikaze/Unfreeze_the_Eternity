using System;
using System.Collections.Generic;
using Unfreeze.Eternity.Map.Regions;

namespace Unfreeze.Eternity.Battle
{
    /// <summary>
    /// Static action data. Content/card-design assemblies build these; the battle core only
    /// interprets <see cref="Range"/> and <see cref="Area"/> for target selection, and executes
    /// the ordered <see cref="EffectUse"/> references in <see cref="Effects"/> when the action
    /// resolves.
    /// </summary>
    public sealed class ActionDefinition
    {
        private readonly List<EffectUse> _effects = new List<EffectUse>();

        public string Id { get; set; }

        public string Name { get; set; }

        public ActionCategory Category { get; set; } = ActionCategory.Attack;

        public CardCostKind CostKind { get; set; } = CardCostKind.Fixed;

        public int BaseCost { get; set; }

        public TargetMode TargetMode { get; set; } = TargetMode.SingleEnemy;

        /// <summary>
        /// Integer range for choosing the effect center. The target cell must be within this hex
        /// distance from the player and have line of attack (terrain blocking).
        /// </summary>
        public int Range { get; set; }

        /// <summary>Reusable area template resolved at the chosen center. May be null.</summary>
        public RegionDefinition Area { get; set; }

        /// <summary>The "消耗" keyword: after resolution the action goes to the exhaust pile.</summary>
        public bool Exhaust { get; set; }

        /// <summary>Movement traits granted to moves performed by this action ("幽灵", etc.).</summary>
        public MovementTraits MovementTraits { get; set; } = MovementTraits.None;

        /// <summary>Extra play precondition checked before payment.</summary>
        public PlayRestrictionKind PlayRestriction { get; set; } = PlayRestrictionKind.None;

        /// <summary>
        /// Optional pre-target range formula. When set, target validation uses this instead of
        /// <see cref="Range"/>; the range is evaluated from the play request before effects run.
        /// </summary>
        public ActionRangeFormula RangeFormula { get; set; }

        public int ResolveRange(
            BattleEngine engine,
            ActionInstance card,
            ActionPlayRequest request)
        {
            if (RangeFormula == null)
            {
                return Range;
            }
            return RangeFormula.Evaluate(engine, card, request);
        }

        public IReadOnlyList<EffectUse> Effects
        {
            get { return _effects; }
        }

        /// <summary>Adds one use of a shared effect definition with this card's parameters.</summary>
        public ActionDefinition AddEffect(
            IEffectDefinition definition,
            EffectParameters parameters = null,
            EffectMetadata metadata = null)
        {
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }
            _effects.Add(new EffectUse(definition, parameters, metadata));
            return this;
        }

        /// <summary>Adds an ordered effect use.</summary>
        public ActionDefinition AddEffect(EffectUse effect)
        {
            if (effect == null)
            {
                throw new ArgumentNullException(nameof(effect));
            }
            _effects.Add(effect);
            return this;
        }

        /// <summary>
        /// Resolves an effect by id from a registry at build/load time, so unknown ids fail early.
        /// </summary>
        public ActionDefinition AddEffect(
            EffectRegistry registry,
            string effectId,
            EffectParameters parameters = null,
            EffectMetadata metadata = null)
        {
            if (registry == null)
            {
                throw new ArgumentNullException(nameof(registry));
            }
            return AddEffect(registry.Get(effectId), parameters, metadata);
        }

        /// <summary>
        /// Compatibility entry point for legacy per-card <see cref="IEffectInstruction"/> callbacks.
        /// Content cards should compose registered effect primitives instead.
        /// </summary>
        public ActionDefinition AddEffect(IEffectInstruction instruction)
        {
            if (instruction == null)
            {
                throw new ArgumentNullException(nameof(instruction));
            }
            _effects.Add(new EffectUse(
                new LegacyInstructionEffect(instruction),
                EmptyEffectParameters.Instance));
            return this;
        }

        public override string ToString()
        {
            return (Name ?? Id ?? "(action)") + " [" + Category + ", cost " + BaseCost + "]";
        }
    }

    /// <summary>A concrete action instance travelling through the piles.</summary>
    public sealed class ActionInstance
    {
        private readonly HashSet<string> _tags = new HashSet<string>(StringComparer.Ordinal);

        internal ActionInstance(ActionDefinition definition)
        {
            Definition = definition ?? throw new ArgumentNullException(nameof(definition));
        }

        public int InstanceId { get; internal set; }

        public ActionDefinition Definition { get; }

        public CardZone Zone { get; internal set; }

        /// <summary>X cost locked when this instance was prepared by a character module.</summary>
        public double LockedX { get; set; }

        /// <summary>
        /// Battle-scoped "固有时" override for this card instance. Null uses the card definition's
        /// base cost. Fixed-cost actions only; cost modifiers still apply on top of this value.
        /// </summary>
        public int? InstanceCostOverride { get; private set; }

        /// <summary>
        /// Cell captured by a delayed card such as 燕返·二段. The card keeps this battle-local
        /// memory instead of changing its shared definition.
        /// </summary>
        public int? RecordedCellId { get; set; }

        public void SetInstanceCost(int cost)
        {
            if (cost < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(cost), cost, "Instance cost must be non-negative.");
            }
            if (Definition.CostKind != CardCostKind.Fixed)
            {
                throw new BattleRuleException(
                    "Instance cost overrides require a fixed-cost action; '" + Definition.Id + "' is X-cost.");
            }
            InstanceCostOverride = cost;
        }

        public void ClearInstanceCostOverride()
        {
            InstanceCostOverride = null;
        }

        public IReadOnlyCollection<string> Tags
        {
            get { return _tags; }
        }

        public bool HasTag(string tag)
        {
            return tag != null && _tags.Contains(tag);
        }

        public void AddTag(string tag)
        {
            if (string.IsNullOrWhiteSpace(tag))
            {
                throw new ArgumentException("Tag must be non-empty.", nameof(tag));
            }
            _tags.Add(tag);
        }

        public bool RemoveTag(string tag)
        {
            return tag != null && _tags.Remove(tag);
        }

        public override string ToString()
        {
            return Definition.Name + "#" + InstanceId + " [" + Zone + "]";
        }
    }

    /// <summary>Choices supplied by the caller when playing an action.</summary>
    public sealed class ActionPlayRequest
    {
        public int? TargetUnitId { get; set; }

        public int? TargetCellId { get; set; }

        /// <summary>Cells after the actor's current cell, consumed by movement instructions.</summary>
        public List<int> MovePath { get; set; } = new List<int>();

        /// <summary>Cards selected in hand for card-specific selection effects.</summary>
        public List<int> SelectedCardIds { get; set; } = new List<int>();

        public object UserData { get; set; }
    }
}
