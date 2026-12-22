using System;
using System.Collections.Generic;

namespace Unfreeze.Eternity.Battle
{
    /// <summary>Stable semantic category of a reusable effect primitive.</summary>
    public enum EffectKind
    {
        Custom = 0,
        DamageSingle = 1,
        DamageArea = 2,
        DrawCards = 3,
        DiscardAllHand = 4,
        GainTimeRuler = 5,
        AddCostModifier = 6,
        BlockDraw = 7,
        SetDisposition = 8,
        MovePath = 9,
        Teleport = 10,
        ApplyStatus = 11,
        GenerateCards = 12,
        MarkCounter = 13,
        DrawToHandSize = 14,
        ExhaustHandCardsByTag = 15,
        ExhaustSelectedHandCards = 16,
        IncreaseCounterCapacity = 17,
        MoveWithDamage = 18,
        RefundTimeRuler = 19,
        SetInstanceCost = 20,
        SummonUnit = 21,
        Sequence = 22,
        Conditional = 23,
        Repeat = 24,
        DiscardSelectedHandCards = 25,
        DiscardDeferredHandCard = 26,
        MoveAwayFromTarget = 27,
        ScheduleSecondaryCard = 28,
        TeleportRecorded = 29,
        MirrorDamageType = 30,
        InterruptMoveIntent = 31,
        ModifyIaiSplash = 32,
        ModifyIaiBehind = 33,
        ModifyIaiDamage = 34,
        DoubleCounterDamage = 35,
        GainIaiOnCounter = 36,
        ArmNextInsightDouble = 37,
        PlayExhaustedIai = 38,
        DoubleMovementLimit = 39,
        PlayWhenDiscarded = 40,
        CostRule = 41,
        DamagePerInsightInHand = 42,
        DamageAreaShieldBreakRepeat = 43,
        SectorDamage = 44
    }

    /// <summary>Stable effect primitive identifiers used by registries and data-driven content.</summary>
    public static class EffectIds
    {
        public const string DamageSingle = "damage.single";
        public const string DamageArea = "damage.area";
        public const string DrawCards = "draw.cards";
        public const string DiscardAllHand = "discard.all_hand";
        public const string GainTimeRuler = "time.gain";
        public const string AddCostModifier = "cost.modify";
        public const string BlockDraw = "draw.block";
        public const string SetDisposition = "disposition.set";
        public const string MovePath = "move.path";
        public const string Teleport = "teleport";
        public const string ApplyStatus = "status.apply";
        public const string GenerateCards = "generate.cards";
        public const string MarkCounter = "counter.mark";
        public const string DrawToHandSize = "draw.to_hand_size";
        public const string ExhaustHandCardsByTag = "exhaust.hand_by_tag";
        public const string ExhaustSelectedHandCards = "exhaust.selected_hand";
        public const string IncreaseCounterCapacity = "counter.increase_capacity";
        public const string MoveWithDamage = "move.with_damage";
        public const string RefundTimeRuler = "time.refund";
        public const string SetInstanceCost = "cost.set_instance";
        public const string SummonUnit = "summon.unit";
        public const string Sequence = "sequence.effect";
        public const string Conditional = "conditional.effect";
        public const string Repeat = "repeat.effect";
        public const string DiscardSelectedHandCards = "discard.selected_hand";
        public const string DiscardDeferredHandCard = "discard.deferred";
        public const string MoveAwayFromTarget = "move.away_from_target";
        public const string ScheduleSecondaryCard = "schedule.secondary_card";
        public const string TeleportRecorded = "teleport.recorded";
        public const string MirrorDamageType = "damage.mirror_type";
        public const string InterruptMoveIntent = "intent.interrupt_move";
        public const string ModifyIaiSplash = "iai.splash";
        public const string ModifyIaiBehind = "iai.behind";
        public const string ModifyIaiDamage = "iai.damage_bonus";
        public const string DoubleCounterDamage = "counter.damage_double";
        public const string GainIaiOnCounter = "counter.gain_iai";
        public const string ArmNextInsightDouble = "insight.double_next";
        public const string PlayExhaustedIai = "exhaust.play_iai";
        public const string DoubleMovementLimit = "movement.double_limit";
        public const string PlayWhenDiscarded = "discard.play_when_discarded";
        public const string CostZeroWhenCounterMarked = "cost.zero_when_counter_marked";
        public const string CostReductionPerDiscard = "cost.reduction_per_discard";
        public const string DamagePerInsightInHand = "damage.per_insight_in_hand";
        public const string DamageAreaShieldBreakRepeat = "damage.area_shield_break_repeat";
        public const string SectorDamage = "damage.sector";

        /// <summary>Compatibility adapter for legacy per-card <see cref="IEffectInstruction"/> objects.</summary>
        public const string LegacyInstruction = "legacy.instruction";
    }

    /// <summary>
    /// Base type for the parameters of one effect use. Parameter objects are card-composition data,
    /// not effect implementations: the shared <see cref="IEffectDefinition"/> interprets them.
    /// </summary>
    public abstract class EffectParameters
    {
    }

    /// <summary>Shared empty parameter object for primitives that need no arguments.</summary>
    public sealed class EmptyEffectParameters : EffectParameters
    {
        public static EmptyEffectParameters Instance { get; } = new EmptyEffectParameters();

        private EmptyEffectParameters()
        {
        }
    }

    /// <summary>
    /// A reusable, stateless basic effect definition. Definitions are shared singletons; all
    /// per-play state belongs to <see cref="EffectContext"/> and all per-card configuration
    /// belongs to <see cref="EffectParameters"/>.
    /// </summary>
    public interface IEffectDefinition
    {
        string Id { get; }

        EffectKind Kind { get; }

        /// <summary>Validates parameter shape and values at composition/load time.</summary>
        void Validate(EffectParameters parameters);

        /// <summary>Validates engine wiring needed to execute this effect, before payment.</summary>
        void ValidateRuntime(BattleEngine engine, EffectParameters parameters);

        void Execute(EffectContext context, EffectParameters parameters);
    }

    /// <summary>Typed base class for effect definitions.</summary>
    public abstract class EffectDefinition<TParameters> : IEffectDefinition
        where TParameters : EffectParameters
    {
        public abstract string Id { get; }

        public abstract EffectKind Kind { get; }

        public void Validate(EffectParameters parameters)
        {
            Validate(RequireParameters(parameters));
        }

        public void ValidateRuntime(BattleEngine engine, EffectParameters parameters)
        {
            if (engine == null)
            {
                throw new ArgumentNullException(nameof(engine));
            }
            ValidateRuntime(engine, RequireParameters(parameters));
        }

        public void Execute(EffectContext context, EffectParameters parameters)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }
            Execute(context, RequireParameters(parameters));
        }

        protected virtual void Validate(TParameters parameters)
        {
        }

        protected virtual void ValidateRuntime(BattleEngine engine, TParameters parameters)
        {
        }

        protected abstract void Execute(EffectContext context, TParameters parameters);

        private TParameters RequireParameters(EffectParameters parameters)
        {
            TParameters typed = parameters as TParameters;
            if (typed == null)
            {
                throw new ArgumentException(
                    "Effect '" + Id + "' requires " + typeof(TParameters).Name + " parameters.",
                    nameof(parameters));
            }
            return typed;
        }

        public override string ToString()
        {
            return Id;
        }
    }

    /// <summary>
    /// One ordered use of a shared effect definition on a card, with this card's parameters.
    /// The use object is per-card composition data; the definition it points to is a singleton.
    /// </summary>
    public sealed class EffectUse
    {
        public EffectUse(
            IEffectDefinition definition,
            EffectParameters parameters = null,
            EffectMetadata metadata = null)
        {
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }
            parameters = parameters ?? EmptyEffectParameters.Instance;
            definition.Validate(parameters);
            metadata = metadata ?? EffectMetadata.Resolve();
            Definition = definition;
            Parameters = parameters;
            Metadata = metadata;
        }

        public IEffectDefinition Definition { get; }

        public EffectParameters Parameters { get; }

        public EffectMetadata Metadata { get; }

        public string Id
        {
            get { return Definition.Id; }
        }

        public EffectKind Kind
        {
            get { return Definition.Kind; }
        }

        public override string ToString()
        {
            return Id;
        }
    }

    /// <summary>ID-to-definition registry. Unknown IDs and duplicate IDs fail explicitly.</summary>
    public sealed class EffectRegistry
    {
        private readonly Dictionary<string, IEffectDefinition> _definitions =
            new Dictionary<string, IEffectDefinition>(StringComparer.Ordinal);

        public EffectRegistry()
        {
        }

        public EffectRegistry(IEnumerable<IEffectDefinition> definitions)
        {
            if (definitions == null)
            {
                throw new ArgumentNullException(nameof(definitions));
            }
            foreach (IEffectDefinition definition in definitions)
            {
                Register(definition);
            }
        }

        public IReadOnlyCollection<IEffectDefinition> Definitions
        {
            get { return _definitions.Values; }
        }

        public void Register(IEffectDefinition definition)
        {
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }
            if (string.IsNullOrWhiteSpace(definition.Id))
            {
                throw new ArgumentException("Effect definition id must be non-empty.", nameof(definition));
            }
            if (_definitions.ContainsKey(definition.Id))
            {
                throw new ArgumentException(
                    "Effect id '" + definition.Id + "' is already registered.",
                    nameof(definition));
            }
            _definitions.Add(definition.Id, definition);
        }

        public bool TryGet(string effectId, out IEffectDefinition definition)
        {
            if (string.IsNullOrEmpty(effectId))
            {
                definition = null;
                return false;
            }
            return _definitions.TryGetValue(effectId, out definition);
        }

        public IEffectDefinition Get(string effectId)
        {
            IEffectDefinition definition;
            if (!TryGet(effectId, out definition))
            {
                throw new KeyNotFoundException("Unknown effect id '" + effectId + "'.");
            }
            return definition;
        }

        public EffectUse CreateUse(string effectId, EffectParameters parameters = null)
        {
            return new EffectUse(Get(effectId), parameters);
        }
    }

    /// <summary>
    /// Compatibility adapter that lets legacy per-card <see cref="IEffectInstruction"/> callbacks
    /// remain executable. Content cards should use registered effect primitives instead.
    /// </summary>
    internal sealed class LegacyInstructionEffect : EffectDefinition<EmptyEffectParameters>
    {
        private readonly IEffectInstruction _instruction;

        public LegacyInstructionEffect(IEffectInstruction instruction)
        {
            _instruction = instruction ?? throw new ArgumentNullException(nameof(instruction));
        }

        public override string Id
        {
            get { return EffectIds.LegacyInstruction; }
        }

        public override EffectKind Kind
        {
            get { return EffectKind.Custom; }
        }

        protected override void Execute(EffectContext context, EmptyEffectParameters parameters)
        {
            _instruction.Execute(context);
        }
    }
}
