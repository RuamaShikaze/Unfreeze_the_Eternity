using System;
using System.Collections.Generic;
using Unfreeze.Eternity.Battle;
using Unfreeze.Eternity.Battle.Characters;
using Unfreeze.Eternity.Map;
using Unfreeze.Eternity.Map.Regions;

namespace Unfreeze.Eternity.Cards
{
    /// <summary>
    /// Runtime action directory.
    /// All 56 cards in 卡牌库/test.db v0.2 are exposed as metadata through <see cref="All"/>.
    /// Battle-ready <see cref="ActionDefinition"/> objects are exposed for the actions in
    /// <see cref="SupportedIds"/>.
    /// </summary>
    public static partial class ActionCatalog
    {
        public static IReadOnlyList<RuntimeActionInfo> All { get; private set; }

        public static string SchemaVersion { get; private set; }

        /// <summary>IDs that have a battle-ready ActionDefinition in this assembly.</summary>
        public static IReadOnlyList<string> SupportedIds { get; private set; }

        /// <summary>Battle-ready definitions, keyed by action ID. Do not mutate the definitions.</summary>
        public static IReadOnlyDictionary<string, ActionDefinition> SupportedDefinitions { get; private set; }

        /// <summary>
        /// Shared effect primitives available to this content assembly (general battle primitives
        /// plus the first character's counter primitives). Used for id-based composition later.
        /// </summary>
        public static EffectRegistry EffectRegistry { get; private set; }

        private static Dictionary<string, RuntimeActionInfo> _byId;

        // Region geometry is currently mirrored from area_templates in 卡牌库/test.db.
        // The action's target mode/center determines where the area is placed.
        private static readonly IReadOnlyDictionary<string, RegionDefinition> AreaTemplates =
            CreateAreaTemplates();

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

            var definitions = BuildDefinitions(_byId);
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
            var effectDefinitions = new List<IEffectDefinition>();
            effectDefinitions.AddRange(BasicEffects.All);
            effectDefinitions.AddRange(CounterEffects.All);
            effectDefinitions.AddRange(AdvancedEffects.All);
            EffectRegistry registry = new EffectRegistry(effectDefinitions);
            EffectRegistry = registry;

            // Generated cards first: 01014 generates 01015, and 01028 generates 01005.
            ActionDefinition iai = CreateBaseDefinition(RequireInfo(infos, "01015"));
            iai.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("damage_single"),
                new DamageSingleParameters(4, DamageType.Normal));

            ActionDefinition mikiri = CreateBaseDefinition(RequireInfo(infos, "01005"));
            mikiri.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("apply_counter_mark"),
                new MarkCounterParameters());

            ActionDefinition nakato = CreateBaseDefinition(RequireInfo(infos, "01014"));
            nakato.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("generate_cards"),
                new GenerateCardsParameters("01015", 3, CardZone.Hand));

            ActionDefinition kanpaku = CreateBaseDefinition(RequireInfo(infos, "01028"));
            kanpaku.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("generate_cards"),
                new GenerateCardsParameters("01005", 2, CardZone.Hand));

            ActionDefinition strike = CreateBaseDefinition(RequireInfo(infos, "01001"));
            strike.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("damage_single"),
                new DamageSingleParameters(6, DamageType.Emp));

            ActionDefinition voidStrike = CreateBaseDefinition(RequireInfo(infos, "01002"));
            voidStrike.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("damage_single"),
                new DamageSingleParameters(6, DamageType.Normal));

            ActionDefinition evade = CreateBaseDefinition(RequireInfo(infos, "01009"));
            evade.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("move"),
                new MovePathParameters(2));

            ActionDefinition empGrenade = CreateBaseDefinition(RequireInfo(infos, "01004"));
            empGrenade.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("damage_area"),
                new DamageAreaParameters(4, DamageType.Emp));

            ActionDefinition windStep = CreateBaseDefinition(RequireInfo(infos, "01007"));
            windStep.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("draw_cards"),
                new DrawCardsParameters(2));
            windStep.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("gain_time_ruler"),
                new GainTimeRulerParameters(20));

            ActionDefinition plasmaRush = CreateBaseDefinition(RequireInfo(infos, "01011"));
            plasmaRush.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("move_with_damage"),
                new MoveWithDamageParameters(3, ValueExpression.Constant(4), DamageType.Emp, Team.Enemy));

            ActionDefinition tacticalRebuild = CreateBaseDefinition(RequireInfo(infos, "01017"));
            tacticalRebuild.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("discard_all_hand"),
                new DiscardAllHandParameters("x"));
            tacticalRebuild.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("draw_cards"),
                new DrawCardsParameters(ValueExpression.Variable("x")));

            ActionDefinition backstepStance = CreateBaseDefinition(RequireInfo(infos, "01020"));
            backstepStance.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("move"),
                new MovePathParameters(2));
            backstepStance.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("generate_cards"),
                new GenerateCardsParameters("01015", 2, CardZone.Hand));

            ActionDefinition sasameyuki = CreateBaseDefinition(RequireInfo(infos, "01021"));
            sasameyuki.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("exhaust_hand_cards_by_tag"),
                new ExhaustHandCardsByTagParameters("01015", "x"));
            sasameyuki.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("damage_area"),
                new DamageAreaParameters(ValueExpression.Variable("x") * 3, DamageType.Normal));

            ActionDefinition sange = CreateBaseDefinition(RequireInfo(infos, "01022"));
            sange.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("exhaust_hand_cards_by_tag"),
                new ExhaustHandCardsByTagParameters("01015", "x"));
            sange.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("damage_single"),
                new DamageSingleParameters(ValueExpression.Variable("x") * 6, DamageType.Normal));

            ActionDefinition ryuten = CreateBaseDefinition(RequireInfo(infos, "01023"));
            ryuten.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("draw_to_hand_size"),
                new DrawToHandSizeParameters(6));

            ActionDefinition ukifuneStance = CreateBaseDefinition(RequireInfo(infos, "01026"));
            ukifuneStance.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("discard_all_hand"),
                new DiscardAllHandParameters("x"));
            ukifuneStance.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("generate_cards"),
                new GenerateCardsParameters("01015", ValueExpression.Variable("x"), CardZone.Hand));

            ActionDefinition mikazuki = CreateBaseDefinition(RequireInfo(infos, "01029"));
            mikazuki.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("increase_counter_capacity"),
                new CounterCapacityParameters(1));

            ActionDefinition inamon = CreateBaseDefinition(RequireInfo(infos, "01013"));
            inamon.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("apply_status"),
                new ApplyStatusParameters(
                    "dao_wen",
                    ActionEffectSchedules.ResolveStatusDurationRounds("01013", 1)));
            inamon.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("refund_time_ruler"),
                new RefundTimeRulerParameters(2),
                ActionEffectSchedules.ResolveMetadata("01013", 2));

            ActionDefinition kaishaku = CreateBaseDefinition(RequireInfo(infos, "01016"));
            kaishaku.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("damage_single"),
                new DamageSingleParameters(8, DamageType.Normal));
            kaishaku.AddEffect(
                BasicEffects.Conditional,
                new ConditionalEffectParameters(
                    ActionEffectSchedules.ResolveCondition("01016", 2),
                    new[]
                    {
                        new EffectUse(
                            BasicEffects.SetDisposition,
                            new SetDispositionParameters(CardDisposition.ReturnToDrawPileTop)),
                        new EffectUse(
                            BasicEffects.SetInstanceCost,
                            new SetInstanceCostParameters(0))
                    },
                    new[]
                    {
                        new EffectUse(
                            BasicEffects.SetDisposition,
                            new SetDispositionParameters(CardDisposition.Discard)),
                        new EffectUse(
                            BasicEffects.SetInstanceCost,
                            new SetInstanceCostParameters(20))
                    }));

            ActionDefinition flashStance = CreateBaseDefinition(RequireInfo(infos, "01018"));
            flashStance.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("generate_cards"),
                new GenerateCardsParameters("01015", 1, CardZone.Hand),
                ActionEffectSchedules.ResolveMetadata("01018", 1));

            ActionDefinition bladeGale = CreateBaseDefinition(RequireInfo(infos, "01024"));
            bladeGale.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("damage_area"),
                new DamageAreaParameters(1, DamageType.Normal),
                ActionEffectSchedules.ResolveMetadata("01024", 1));

            ActionDefinition kijin = CreateBaseDefinition(RequireInfo(infos, "01027"));
            kijin.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("damage_single"),
                new DamageSingleParameters(5, DamageType.Normal));
            if (ActionEffectSchedules.IsRepeat("01027", 2))
            {
                kijin.AddEffect(
                    BasicEffects.Repeat,
                    new RepeatEffectParameters(
                        ActionEffectSchedules.ResolveRepeatCount("01027", 2),
                        new[]
                        {
                            new EffectUse(
                                BasicEffects.DamageSingle,
                                new DamageSingleParameters(3, DamageType.Normal))
                        }));
            }
            else
            {
                kijin.AddEffect(
                    registry,
                    ActionEffectTypeMap.GetEffectId("damage_single"),
                    new DamageSingleParameters(3, DamageType.Normal));
            }

            ActionDefinition slashGale = CreateBaseDefinition(RequireInfo(infos, "01003"));
            slashGale.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("damage_area"),
                new DamageAreaParameters(ValueExpression.X / 4, DamageType.Normal));

            ActionDefinition kamaitachi = CreateBaseDefinition(RequireInfo(infos, "01006"));
            kamaitachi.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("modify_cost"),
                new AddCostModifierParameters(CostModifierKind.Percent, -20));

            ActionDefinition placeDecoy = CreateBaseDefinition(RequireInfo(infos, "01008"));
            placeDecoy.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("summon_unit"),
                new SummonUnitParameters(new Decoy()));

            ActionDefinition kesagiri = CreateBaseDefinition(RequireInfo(infos, "01010"));
            kesagiri.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("move"),
                new MovePathParameters(1));
            kesagiri.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("damage_single"),
                new DamageSingleParameters(5, DamageType.Normal));
            kesagiri.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("move"),
                new MovePathParameters(1));

            ActionDefinition sianweistan = CreateBaseDefinition(RequireInfo(infos, "01012"));
            sianweistan.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("modify_cost"),
                new AddCostModifierParameters(CostModifierKind.SetToZero, 0));
            sianweistan.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("block_draw"),
                EmptyEffectParameters.Instance);

            ActionDefinition senchigarasu = CreateBaseDefinition(RequireInfo(infos, "01019"));
            senchigarasu.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("exhaust_selected_hand_cards"),
                new ExhaustSelectedHandCardsParameters("x", 1, -1));
            senchigarasu.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("teleport"),
                TeleportParameters.ToTargetCell());

            ActionDefinition kyomuTokai = CreateBaseDefinition(RequireInfo(infos, "01025"));
            kyomuTokai.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("damage_area"),
                new DamageAreaParameters(60, DamageType.Normal));

            var definitions = new Dictionary<string, ActionDefinition>(StringComparer.Ordinal)
            {
                { "01001", strike },
                { "01002", voidStrike },
                { "01003", slashGale },
                { "01004", empGrenade },
                { "01005", mikiri },
                { "01006", kamaitachi },
                { "01007", windStep },
                { "01008", placeDecoy },
                { "01009", evade },
                { "01010", kesagiri },
                { "01011", plasmaRush },
                { "01012", sianweistan },
                { "01013", inamon },
                { "01014", nakato },
                { "01015", iai },
                { "01016", kaishaku },
                { "01017", tacticalRebuild },
                { "01018", flashStance },
                { "01019", senchigarasu },
                { "01020", backstepStance },
                { "01021", sasameyuki },
                { "01022", sange },
                { "01023", ryuten },
                { "01024", bladeGale },
                { "01025", kyomuTokai },
                { "01026", ukifuneStance },
                { "01027", kijin },
                { "01028", kanpaku },
                { "01029", mikazuki },
            };
            AddNewCardDefinitions(definitions, registry, infos);
            foreach (KeyValuePair<string, ActionDefinition> entry in definitions)
            {
                IReadOnlyList<string> generatedIds =
                    ActionEffectQueries.GetGeneratedActionIds(entry.Value);
                for (int i = 0; i < generatedIds.Count; i++)
                {
                    if (!definitions.ContainsKey(generatedIds[i]))
                    {
                        throw new InvalidOperationException(
                            "Action '" + entry.Key + "' generates unknown action id '" +
                            generatedIds[i] + "'.");
                    }
                }
            }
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
            if (!info.Range.HasValue && string.IsNullOrEmpty(info.RangeFormula))
            {
                throw new InvalidOperationException(
                    "Supported action '" + info.Id + "' has no range or range formula.");
            }

            var definition = new ActionDefinition
            {
                Id = info.Id,
                Name = info.NameZh,
                Category = info.Category,
                CostKind = info.CostKind,
                BaseCost = info.BaseCost,
                TargetMode = info.TargetMode,
                Range = info.Range ?? 0,
                Exhaust = info.Exhaust,
                MovementTraits = info.MovementTraits,
                PlayRestriction = ParsePlayRestriction(info.PlayRestriction, info.Id),
                RangeFormula = ParseRangeFormula(info.RangeFormula, info.Id),
            };
            if (!string.IsNullOrEmpty(info.AreaTemplateId))
            {
                RegionDefinition area;
                if (!AreaTemplates.TryGetValue(info.AreaTemplateId, out area))
                {
                    throw new InvalidOperationException(
                        "Action '" + info.Id + "' references unknown area template '" +
                        info.AreaTemplateId + "'.");
                }
                definition.Area = area;
            }
            return definition;
        }

        private static ActionRangeFormula ParseRangeFormula(string formula, string actionId)
        {
            if (string.IsNullOrWhiteSpace(formula))
            {
                return null;
            }
            string text = formula.Replace(" ", string.Empty).ToLowerInvariant();
            int xIndex = text.IndexOf('x');
            if (xIndex < 0)
            {
                throw new InvalidOperationException(
                    "Action '" + actionId + "' has unsupported range_formula '" + formula + "'.");
            }
            string prefix = text.Substring(0, xIndex);
            string suffix = text.Substring(xIndex + 1);
            int multiplier = 1;
            if (prefix.Length > 0)
            {
                if (!prefix.EndsWith("*", StringComparison.Ordinal) ||
                    !int.TryParse(prefix.Substring(0, prefix.Length - 1), out multiplier) ||
                    multiplier <= 0)
                {
                    throw new InvalidOperationException(
                        "Action '" + actionId + "' has unsupported range_formula '" +
                        formula + "'.");
                }
            }
            int offset = 0;
            if (suffix.Length > 0 && !int.TryParse(suffix, out offset))
            {
                throw new InvalidOperationException(
                    "Action '" + actionId + "' has unsupported range_formula '" + formula + "'.");
            }
            return ActionRangeFormula.SelectedCardCount(multiplier, offset);
        }

        private static PlayRestrictionKind ParsePlayRestriction(string restriction, string actionId)
        {
            if (string.IsNullOrWhiteSpace(restriction))
            {
                return PlayRestrictionKind.None;
            }
            if (restriction == "draw_pile_empty")
            {
                return PlayRestrictionKind.DrawPileEmpty;
            }
            throw new InvalidOperationException(
                "Action '" + actionId + "' has unsupported play_restriction '" + restriction + "'.");
        }

        private static IReadOnlyDictionary<string, RegionDefinition> CreateAreaTemplates()
        {
            var templates = new Dictionary<string, RegionDefinition>(StringComparer.Ordinal);
            AddDiskAreaTemplate(
                templates,
                "disk_r1_attack",
                "半径1六边形范围（攻击遮挡）",
                1,
                RegionObstacleFilter.AttackRange);
            AddDiskAreaTemplate(
                templates,
                "disk_r2 attack",
                "正六边形两圈",
                2,
                RegionObstacleFilter.AttackRange);
            AddDiskAreaTemplate(
                templates,
                "disk r6 attack",
                "半径6六边形范围",
                6,
                RegionObstacleFilter.AttackRange);
            AddDiskAreaTemplate(
                templates,
                "disk_r3_attack",
                "半径3六边形范围（攻击遮挡）",
                3,
                RegionObstacleFilter.AttackRange);
            AddDiskAreaTemplate(
                templates,
                "disk_r5_attack",
                "半径5六边形范围（攻击遮挡）",
                5,
                RegionObstacleFilter.AttackRange);
            return templates;
        }

        private static void AddDiskAreaTemplate(
            IDictionary<string, RegionDefinition> templates,
            string templateId,
            string displayName,
            int radius,
            RegionObstacleFilter obstacleFilter)
        {
            var region = new RegionDefinition(templateId, displayName)
            {
                Kind = RegionKinds.ActionRange,
                ObstacleFilter = obstacleFilter,
            };
            foreach (HexCoord coord in HexMath.GetDisk(HexCoord.Origin, radius))
            {
                region.AddCell(coord);
            }
            templates.Add(templateId, region);
        }
    }

    /// <summary>Exposes the card catalog's generated/battle definitions through the battle core hook.</summary>
    public sealed class ActionCatalogDefinitionResolver : IActionDefinitionResolver
    {
        public static ActionCatalogDefinitionResolver Instance { get; } = new ActionCatalogDefinitionResolver();

        private ActionCatalogDefinitionResolver()
        {
        }

        public bool TryResolveActionDefinition(string actionId, out ActionDefinition definition)
        {
            return ActionCatalog.TryGetDefinition(actionId, out definition);
        }
    }
}
