using System;
using System.Collections.Generic;
using Unfreeze.Eternity.Map.Regions;

namespace Unfreeze.Eternity.Battle
{
    /// <summary>
    /// Static action data. Content/card-design assemblies build these; the battle core only
    /// interprets <see cref="Range"/> and <see cref="Area"/> for target selection, and executes
    /// <see cref="Effects"/> in order when the action resolves.
    /// </summary>
    public sealed class ActionDefinition
    {
        private readonly List<IEffectInstruction> _effects = new List<IEffectInstruction>();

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

        public IReadOnlyList<IEffectInstruction> Effects
        {
            get { return _effects; }
        }

        public ActionDefinition AddEffect(IEffectInstruction effect)
        {
            if (effect == null)
            {
                throw new ArgumentNullException(nameof(effect));
            }
            _effects.Add(effect);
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
        public int LockedX { get; set; }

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
