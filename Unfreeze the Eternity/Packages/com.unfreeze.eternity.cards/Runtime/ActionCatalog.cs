using System;
using System.Collections.Generic;
using Unfreeze.Eternity.Battle;
using Unfreeze.Eternity.Battle.Characters;

namespace Unfreeze.Eternity.Cards
{
    /// <summary>
    /// Runtime action directory.
    /// All 29 cards in 卡牌库/test.db v0.2 are exposed as metadata through <see cref="All"/>.
    /// Battle-ready <see cref="ActionDefinition"/> objects are exposed for the actions in
    /// <see cref="SupportedIds"/>; the others currently have no effect-instruction port.
    /// </summary>
    public static class ActionCatalog
    {
        public static IReadOnlyList<RuntimeActionInfo> All { get; private set; }

        public static string SchemaVersion { get; private set; }

        /// <summary>IDs that have a battle-ready ActionDefinition in this assembly.</summary>
        public static IReadOnlyList<string> SupportedIds { get; private set; }

        /// <summary>Battle-ready definitions, keyed by action ID. Do not mutate the definitions.</summary>
        public static IReadOnlyDictionary<string, ActionDefinition> SupportedDefinitions { get; private set; }

        private static Dictionary<string, RuntimeActionInfo> _byId;

        static ActionCatalog()
        {
            SchemaVersion = GeneratedCardMetadata.SchemaVersion;
            All = Array.AsReadOnly(GeneratedCardMetadata.Actions);

            _byId = new Dictionary<string, RuntimeActionInfo>(StringComparer.Ordinal);
            for (int i = 0; i < GeneratedCardMetadata.Actions.Length; i++)
            {
                RuntimeActionInfo info = GeneratedCardMetadata.Actions[i];
                _byId.Add(info.Id, info);
            }

            Dictionary<string, ActionDefinition> definitions = BuildDefinitions(_byId);
            SupportedDefinitions = definitions;

            var supportedIds = new List<string>(definitions.Keys);
            supportedIds.Sort(StringComparer.Ordinal);
            SupportedIds = Array.AsReadOnly(supportedIds.ToArray());
        }

        public static bool TryGetInfo(string actionId, out RuntimeActionInfo info)
        {
            if (string.IsNullOrEmpty(actionId))
            {
                info = null;
                return false;
            }
            return _byId.TryGetValue(actionId, out info);
        }

        public static RuntimeActionInfo GetInfo(string actionId)
        {
            RuntimeActionInfo info;
            if (!TryGetInfo(actionId, out info))
            {
                throw new KeyNotFoundException("Unknown action id '" + actionId + "'.");
            }
            return info;
        }

        public static bool IsSupported(string actionId)
        {
            return !string.IsNullOrEmpty(actionId) && SupportedDefinitions.ContainsKey(actionId);
        }

        public static bool TryGetDefinition(string actionId, out ActionDefinition definition)
        {
            if (string.IsNullOrEmpty(actionId))
            {
                definition = null;
                return false;
            }
            return SupportedDefinitions.TryGetValue(actionId, out definition);
        }

        public static ActionDefinition GetDefinition(string actionId)
        {
            ActionDefinition definition;
            if (!TryGetDefinition(actionId, out definition))
            {
                throw new KeyNotFoundException(
                    "Action '" + actionId + "' has metadata but no battle-ready ActionDefinition yet.");
            }
            return definition;
        }

        /// <summary>
        /// Returns a new dictionary containing only the battle-ready definitions. Values reference
        /// the shared catalog definitions (so generated cards such as 01015/01005 stay identical).
        /// </summary>
        public static Dictionary<string, ActionDefinition> CreateSupportedDefinitionMap()
        {
            return new Dictionary<string, ActionDefinition>(SupportedDefinitions, StringComparer.Ordinal);
        }

        private static Dictionary<string, ActionDefinition> BuildDefinitions(
            IReadOnlyDictionary<string, RuntimeActionInfo> infos)
        {
            // Generated cards first: 01014 generates 01015, and 01028 generates 01005.
            ActionDefinition iai = CreateBaseDefinition(RequireInfo(infos, "01015"));
            iai.AddEffect(new DamageTargetInstruction(4, DamageType.Normal));

            ActionDefinition mikiri = CreateBaseDefinition(RequireInfo(infos, "01005"));
            mikiri.AddEffect(new DelegateInstruction(MarkCounterSelectedCard));

            ActionDefinition nakato = CreateBaseDefinition(RequireInfo(infos, "01014"));
            nakato.AddEffect(new GenerateCardsInstruction(iai, 3, CardZone.Hand));

            ActionDefinition kanpaku = CreateBaseDefinition(RequireInfo(infos, "01028"));
            kanpaku.AddEffect(new GenerateCardsInstruction(mikiri, 2, CardZone.Hand));

            ActionDefinition strike = CreateBaseDefinition(RequireInfo(infos, "01001"));
            strike.AddEffect(new DamageTargetInstruction(6, DamageType.Emp));

            ActionDefinition voidStrike = CreateBaseDefinition(RequireInfo(infos, "01002"));
            voidStrike.AddEffect(new DamageTargetInstruction(6, DamageType.Normal));

            ActionDefinition evade = CreateBaseDefinition(RequireInfo(infos, "01009"));
            evade.AddEffect(new MovePathInstruction(3));

            var definitions = new Dictionary<string, ActionDefinition>(StringComparer.Ordinal)
            {
                { "01001", strike },
                { "01002", voidStrike },
                { "01005", mikiri },
                { "01009", evade },
                { "01014", nakato },
                { "01015", iai },
                { "01028", kanpaku },
            };
            return definitions;
        }

        private static RuntimeActionInfo RequireInfo(
            IReadOnlyDictionary<string, RuntimeActionInfo> infos,
            string actionId)
        {
            RuntimeActionInfo info;
            if (!infos.TryGetValue(actionId, out info))
            {
                throw new InvalidOperationException(
                    "Generated card metadata is missing supported action '" + actionId + "'.");
            }
            return info;
        }

        private static ActionDefinition CreateBaseDefinition(RuntimeActionInfo info)
        {
            if (!info.Range.HasValue)
            {
                throw new InvalidOperationException(
                    "Supported action '" + info.Id + "' has no integer range.");
            }

            return new ActionDefinition
            {
                Id = info.Id,
                Name = info.NameZh,
                Category = info.Category,
                CostKind = info.CostKind,
                BaseCost = info.BaseCost,
                TargetMode = info.TargetMode,
                Range = info.Range.Value,
                Exhaust = info.Exhaust,
                MovementTraits = info.MovementTraits,
            };
        }

        private static void MarkCounterSelectedCard(EffectContext context)
        {
            CounterModule module = context.Engine.GetModule<CounterModule>();
            if (module == null)
            {
                return;
            }

            ActionInstance chosen = null;
            List<int> selected = context.Request.SelectedCardIds;
            if (selected != null && selected.Count > 0)
            {
                for (int i = 0; i < selected.Count && chosen == null; i++)
                {
                    ActionInstance candidate;
                    if (context.Engine.Cards.TryGetCard(selected[i], out candidate) &&
                        candidate.Zone == CardZone.Hand &&
                        candidate.InstanceId != context.Action.InstanceId &&
                        !module.IsMarked(candidate))
                    {
                        chosen = candidate;
                    }
                }
            }

            if (chosen == null)
            {
                IReadOnlyList<ActionInstance> hand = context.Engine.Cards.Hand;
                for (int i = 0; i < hand.Count; i++)
                {
                    ActionInstance candidate = hand[i];
                    if (candidate.InstanceId != context.Action.InstanceId && !module.IsMarked(candidate))
                    {
                        chosen = candidate;
                        break;
                    }
                }
            }

            if (chosen != null)
            {
                module.MarkForCounter(chosen);
            }
        }
    }
}
