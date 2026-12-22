using System;
using System.Collections.Generic;
using Unfreeze.Eternity.Battle;
using Unfreeze.Eternity.Battle.Characters;
using Unfreeze.Eternity.Cards;
using Unfreeze.Eternity.Map;
using Unfreeze.Eternity.Map.Regions;

namespace CardCatalog.Tests
{
    internal static partial class Program
    {
        private static int _passed;
        private static int _failed;

        private static int Main()
        {
            Run("MetadataAllActions", MetadataAllActions);
            Run("MetadataLookupAndAvailability", MetadataLookupAndAvailability);
            Run("DefinitionStructure", DefinitionStructure);
            Run("NewCardDefinitions", NewCardDefinitions);
            Run("NewTriggerCardDefinitions", NewTriggerCardDefinitions);
            Run("FinalCardDefinitions", FinalCardDefinitions);
            Run("EffectTypeMapIsFixedAndComplete", EffectTypeMapIsFixedAndComplete);
            Run("EffectPrimitivesAreSharedSingletons", EffectPrimitivesAreSharedSingletons);
            Run("InvalidEffectIdsAndParametersFailEarly", InvalidEffectIdsAndParametersFailEarly);
            Run("GeneratedCardsReferenceSharedDefinitions", GeneratedCardsReferenceSharedDefinitions);
            Run("GeneratedCardsResolveByActionIdAndFailExplicitly", GeneratedCardsResolveByActionIdAndFailExplicitly);
            Run("PlayStrikeAndVoidStrike", PlayStrikeAndVoidStrike);
            Run("PlayEvade", PlayEvade);
            Run("PlayGenerateActions", PlayGenerateActions);
            Run("PlayNewCompositeCards", PlayNewCompositeCards);
            Run("PlayTriggerCardCompositions", PlayTriggerCardCompositions);
            Run("PlayFinalCardCompositions", PlayFinalCardCompositions);
            Run("PlayMikiriMarksSelectedCard", PlayMikiriMarksSelectedCard);
            Run("PlayMikiriAutoSelectsFirstLegalCard", PlayMikiriAutoSelectsFirstLegalCard);
            Run("CounterMarkPrimitiveHonorsAutoSelectParameter", CounterMarkPrimitiveHonorsAutoSelectParameter);
            Run("SecondWaveDiscardAndCost", SecondWaveDiscardAndCost);
            Run("SecondWaveMovementAndDelay", SecondWaveMovementAndDelay);
            Run("SecondWaveIaiStances", SecondWaveIaiStances);
            Run("SecondWaveCounterStances", SecondWaveCounterStances);
            Run("SecondWaveIntentAndTriggers", SecondWaveIntentAndTriggers);
            Run("SecondWaveAreaAttacks", SecondWaveAreaAttacks);

            Console.WriteLine();
            Console.WriteLine("PASSED=" + _passed + " FAILED=" + _failed);
            return _failed == 0 ? 0 : 1;
        }

        private static void Run(string name, Action test)
        {
            try
            {
                test();
                _passed++;
                Console.WriteLine("PASS " + name);
            }
            catch (Exception exception)
            {
                _failed++;
                Console.WriteLine("FAIL " + name + ": " + exception.GetType().Name + ": " + exception.Message);
            }
        }

        private static void MetadataAllActions()
        {
            Equal(56, ActionCatalog.All.Count, "all metadata count");
            Equal("0.2", ActionCatalog.SchemaVersion, "schema version");
            Equal(8, Enum.GetValues(typeof(ActionCategory)).Length, "action category enum count");

            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < ActionCatalog.All.Count; i++)
            {
                RuntimeActionInfo info = ActionCatalog.All[i];
                True(!string.IsNullOrWhiteSpace(info.Id), "id should be present");
                True(seen.Add(info.Id), "duplicate action id " + info.Id);
                True(!string.IsNullOrWhiteSpace(info.NameZh), info.Id + " name_zh");
                True(!string.IsNullOrWhiteSpace(info.NameEn), info.Id + " name_en");
                True(!string.IsNullOrWhiteSpace(info.Rarity), info.Id + " rarity");
                True(!string.IsNullOrWhiteSpace(info.Description), info.Id + " description");
            }
        }

        private static void MetadataLookupAndAvailability()
        {
            RuntimeActionInfo strike;
            True(ActionCatalog.TryGetInfo("01001", out strike), "01001 should exist");
            Equal("打击", strike.NameZh, "01001 name_zh");
            Equal(ActionCategory.Attack, strike.Category, "01001 category");
            Equal(CardCostKind.Fixed, strike.CostKind, "01001 cost kind");
            Equal(15, strike.BaseCost, "01001 base cost");
            Equal(TargetMode.SingleEnemy, strike.TargetMode, "01001 target mode");
            Equal(1, strike.Range, "01001 range");

            RuntimeActionInfo slashGale = ActionCatalog.GetInfo("01003");
            Equal(CardCostKind.X, slashGale.CostKind, "01003 X cost");
            Equal(0, slashGale.BaseCost, "01003 base cost placeholder");
            Equal("X", slashGale.CostDisplay, "01003 cost display");
            Equal("disk_r2 attack", slashGale.AreaTemplateId, "01003 area template");
            True(ActionCatalog.IsSupported("01003"), "01003 has a battle definition");

            RuntimeActionInfo voidBlade = ActionCatalog.GetInfo("01025");
            Equal("draw_pile_empty", voidBlade.PlayRestriction, "01025 play restriction");
            RuntimeActionInfo scatter = ActionCatalog.GetInfo("01019");
            Equal("x", scatter.RangeFormula, "01019 range formula metadata");
            True(scatter.Range == null, "01019 uses dynamic range");

            RuntimeActionInfo ignored;
            True(!ActionCatalog.TryGetInfo("99999", out ignored), "unknown id");
            True(!ActionCatalog.TryGetInfo("", out ignored), "empty id");
            ActionDefinition slashGaleDefinition;
            True(ActionCatalog.TryGetDefinition("01003", out slashGaleDefinition),
                "01003 has a definition");
            Throws<KeyNotFoundException>(() => ActionCatalog.GetDefinition("99999"),
                "unknown definition id throws");
        }

        private static void DefinitionStructure()
        {
            Equal(56, ActionCatalog.SupportedIds.Count, "supported id count");
            SequenceEqual(
                new[]
                {
                    "01001", "01002", "01003", "01004", "01005", "01006", "01007", "01008",
                    "01009", "01010", "01011", "01012", "01013", "01014", "01015", "01016",
                    "01017", "01018", "01019", "01020", "01021", "01022", "01023", "01024",
                    "01025", "01026", "01027", "01028", "01029", "01030", "01031", "01032",
                    "01033", "01034", "01035", "01036", "01037", "01038", "01039", "01040",
                    "01041", "01042", "01043", "01044", "01045", "01046", "01047", "01048",
                    "01049", "01050", "01051", "01052", "01053", "01054", "01055", "01056",
                },
                ActionCatalog.SupportedIds,
                "supported id list");

            ActionDefinition strike = ActionCatalog.GetDefinition("01001");
            Equal("01001", strike.Id, "strike id");
            Equal("打击", strike.Name, "strike name");
            Equal(15, strike.BaseCost, "strike cost");
            Equal(TargetMode.SingleEnemy, strike.TargetMode, "strike target");
            Equal(1, strike.Range, "strike range");
            Equal(1, strike.Effects.Count, "strike effect count");
            Equal(EffectIds.DamageSingle, strike.Effects[0].Id, "strike effect id");
            Equal(EffectKind.DamageSingle, strike.Effects[0].Kind, "strike effect kind");
            True(ReferenceEquals(BasicEffects.DamageSingle, strike.Effects[0].Definition),
                "strike references the shared damage primitive");
            Equal(DamageType.Emp, ((DamageSingleParameters)strike.Effects[0].Parameters).Type,
                "strike damage type");
            Equal(6d, ((DamageSingleParameters)strike.Effects[0].Parameters).Amount.ConstantValue,
                "strike damage amount");

            ActionDefinition voidStrike = ActionCatalog.GetDefinition("01002");
            True(ReferenceEquals(strike.Effects[0].Definition, voidStrike.Effects[0].Definition),
                "strike and void strike share the damage primitive");
            Equal(DamageType.Normal, ((DamageSingleParameters)voidStrike.Effects[0].Parameters).Type,
                "void strike damage type");

            ActionDefinition evade = ActionCatalog.GetDefinition("01009");
            Equal(EffectIds.MovePath, evade.Effects[0].Id, "evade move effect id");
            True(ReferenceEquals(BasicEffects.MovePath, evade.Effects[0].Definition),
                "evade references the shared move primitive");
            Equal(2, ((MovePathParameters)evade.Effects[0].Parameters).MaxSteps, "evade max steps");

            ActionDefinition iai = ActionCatalog.GetDefinition("01015");
            Equal(0, iai.BaseCost, "iai cost");
            Equal(1, iai.Range, "iai range");
            True(iai.Exhaust, "iai exhaust");
            Equal(1, iai.Effects.Count, "iai effect count");
            True(ReferenceEquals(strike.Effects[0].Definition, iai.Effects[0].Definition),
                "iai and strike share the damage primitive");
            Equal(4d, ((DamageSingleParameters)iai.Effects[0].Parameters).Amount.ConstantValue, "iai damage amount");

            ActionDefinition mikiri = ActionCatalog.GetDefinition("01005");
            True(mikiri.Exhaust, "mikiri exhaust");
            Equal(EffectIds.MarkCounter, mikiri.Effects[0].Id, "mikiri effect id");
            Equal(EffectKind.MarkCounter, mikiri.Effects[0].Kind, "mikiri effect kind");
            True(ReferenceEquals(CounterEffects.MarkCounter, mikiri.Effects[0].Definition),
                "mikiri references the shared counter-mark primitive");
            True(mikiri.Effects[0].Parameters is MarkCounterParameters,
                "mikiri uses counter-mark parameters");

            for (int i = 0; i < ActionCatalog.SupportedIds.Count; i++)
            {
                ActionDefinition supported = ActionCatalog.GetDefinition(ActionCatalog.SupportedIds[i]);
                for (int effectIndex = 0; effectIndex < supported.Effects.Count; effectIndex++)
                {
                    True(supported.Effects[effectIndex].Kind != EffectKind.Custom,
                        supported.Id + " must not use a per-card legacy instruction");
                }
            }

            Dictionary<string, ActionDefinition> map = ActionCatalog.CreateSupportedDefinitionMap();
            Equal(56, map.Count, "definition map count");
            True(ReferenceEquals(map["01001"], strike), "definition map shares strike instance");
            True(ReferenceEquals(map["01015"], iai), "definition map shares iai instance");
        }

        private static void NewCardDefinitions()
        {
            ActionDefinition grenade = ActionCatalog.GetDefinition("01004");
            Equal(1, grenade.Effects.Count, "01004 effect count");
            Equal(EffectIds.DamageArea, grenade.Effects[0].Id, "01004 effect id");
            Equal(4d, ((DamageAreaParameters)grenade.Effects[0].Parameters).Amount.ConstantValue,
                "01004 damage amount");
            Equal(DamageType.Emp, ((DamageAreaParameters)grenade.Effects[0].Parameters).Type,
                "01004 damage type");
            True(grenade.Exhaust, "01004 exhaust");
            True(grenade.Area != null, "01004 area");
            Equal(7, grenade.Area.CellCount, "01004 area cell count");
            Equal(RegionObstacleFilter.AttackRange, grenade.Area.ObstacleFilter, "01004 area filter");

            ActionDefinition windStep = ActionCatalog.GetDefinition("01007");
            Equal(2, windStep.Effects.Count, "01007 effect count");
            Equal(EffectIds.DrawCards, windStep.Effects[0].Id, "01007 draw effect");
            Equal(2d, ((DrawCardsParameters)windStep.Effects[0].Parameters).Count.ConstantValue,
                "01007 draw count");
            Equal(EffectIds.GainTimeRuler, windStep.Effects[1].Id, "01007 time effect");
            Equal(20d, ((GainTimeRulerParameters)windStep.Effects[1].Parameters).Amount.ConstantValue,
                "01007 time gain");

            ActionDefinition plasmaRush = ActionCatalog.GetDefinition("01011");
            Equal(1, plasmaRush.Effects.Count, "01011 effect count");
            Equal(EffectIds.MoveWithDamage, plasmaRush.Effects[0].Id, "01011 effect id");
            MoveWithDamageParameters plasma = (MoveWithDamageParameters)plasmaRush.Effects[0].Parameters;
            Equal(3, plasma.MaxSteps, "01011 max steps");
            Equal(4d, plasma.Amount.ConstantValue, "01011 damage amount");
            Equal(DamageType.Emp, plasma.Type, "01011 damage type");
            Equal(Team.Enemy, plasma.TargetTeam, "01011 targets enemies");
            True(plasma.PassThroughUnits, "01011 passes through units");

            ActionDefinition tacticalRebuild = ActionCatalog.GetDefinition("01017");
            Equal(2, tacticalRebuild.Effects.Count, "01017 effect count");
            Equal("x", ((DiscardAllHandParameters)tacticalRebuild.Effects[0].Parameters).CountVariable,
                "01017 discard count variable");
            Equal(EffectIds.DrawCards, tacticalRebuild.Effects[1].Id, "01017 draw effect");
            True(!((DrawCardsParameters)tacticalRebuild.Effects[1].Parameters).Count.IsConstant,
                "01017 draw count uses x");

            ActionDefinition backstep = ActionCatalog.GetDefinition("01020");
            Equal(2, backstep.Effects.Count, "01020 effect count");
            Equal(2, ((MovePathParameters)backstep.Effects[0].Parameters).MaxSteps, "01020 move steps");
            Equal(EffectIds.GenerateCards, backstep.Effects[1].Id, "01020 generate effect");
            Equal("01015", ((GenerateCardsParameters)backstep.Effects[1].Parameters).GeneratedActionId,
                "01020 generated card");
            Equal(2d, ((GenerateCardsParameters)backstep.Effects[1].Parameters).Count.ConstantValue,
                "01020 generated count");

            ActionDefinition sasameyuki = ActionCatalog.GetDefinition("01021");
            Equal(2, sasameyuki.Effects.Count, "01021 effect count");
            Equal("01015", ((ExhaustHandCardsByTagParameters)sasameyuki.Effects[0].Parameters).CardTag,
                "01021 exhaust tag");
            Equal("x", ((ExhaustHandCardsByTagParameters)sasameyuki.Effects[0].Parameters).CountVariable,
                "01021 exhaust count variable");
            True(sasameyuki.Area != null && sasameyuki.Area.CellCount == 7, "01021 area");
            Equal(EffectIds.DamageArea, sasameyuki.Effects[1].Id, "01021 damage effect");

            ActionDefinition sange = ActionCatalog.GetDefinition("01022");
            Equal(2, sange.Effects.Count, "01022 effect count");
            Equal("x", ((ExhaustHandCardsByTagParameters)sange.Effects[0].Parameters).CountVariable,
                "01022 exhaust count variable");
            Equal(EffectIds.DamageSingle, sange.Effects[1].Id, "01022 damage effect");
            True(!((DamageSingleParameters)sange.Effects[1].Parameters).Amount.IsConstant,
                "01022 damage uses x");

            ActionDefinition ryuten = ActionCatalog.GetDefinition("01023");
            Equal(1, ryuten.Effects.Count, "01023 effect count");
            Equal(EffectIds.DrawToHandSize, ryuten.Effects[0].Id, "01023 effect id");
            Equal(6d, ((DrawToHandSizeParameters)ryuten.Effects[0].Parameters).HandSize.ConstantValue,
                "01023 hand size");

            ActionDefinition ukifune = ActionCatalog.GetDefinition("01026");
            Equal(2, ukifune.Effects.Count, "01026 effect count");
            Equal("x", ((DiscardAllHandParameters)ukifune.Effects[0].Parameters).CountVariable,
                "01026 discard count variable");
            Equal(EffectIds.GenerateCards, ukifune.Effects[1].Id, "01026 generate effect");
            True(!((GenerateCardsParameters)ukifune.Effects[1].Parameters).Count.IsConstant,
                "01026 generate count uses x");

            ActionDefinition mikazuki = ActionCatalog.GetDefinition("01029");
            Equal(1, mikazuki.Effects.Count, "01029 effect count");
            Equal(EffectIds.IncreaseCounterCapacity, mikazuki.Effects[0].Id, "01029 effect id");
            Equal(1d, ((CounterCapacityParameters)mikazuki.Effects[0].Parameters).Amount.ConstantValue,
                "01029 capacity amount");
        }

        private static void NewTriggerCardDefinitions()
        {
            ActionDefinition inamon = ActionCatalog.GetDefinition("01013");
            Equal(2, inamon.Effects.Count, "01013 effect count");
            ApplyStatusParameters status = (ApplyStatusParameters)inamon.Effects[0].Parameters;
            Equal("dao_wen", status.StatusId, "01013 status id");
            Equal(2, status.DurationRounds, "01013 status duration");
            EffectUse refund = inamon.Effects[1];
            Equal(EffectIds.RefundTimeRuler, refund.Id, "01013 trigger effect id");
            Equal(EffectTiming.Trigger, refund.Metadata.Timing, "01013 trigger timing");
            True(refund.Metadata.TriggerEvent == TriggerType.CardTargeted, "01013 trigger event");
            Equal(EffectDurationKind.Rounds, refund.Metadata.Duration.Kind, "01013 trigger duration kind");
            Equal(2, refund.Metadata.Duration.RoundCount, "01013 trigger rounds");
            True(refund.Metadata.Condition != null &&
                 refund.Metadata.Condition.Id == "target_has_status",
                "01013 trigger condition");
            Equal(2d, ((RefundTimeRulerParameters)refund.Parameters).Amount.ConstantValue,
                "01013 refund amount");
            RuntimeActionEffectSchedule inamonSchedule = ActionEffectSchedules.Get("01013", 2);
            Equal("trigger", inamonSchedule.Timing, "01013 generated schedule timing");
            Equal("card_targeted", inamonSchedule.TriggerEvent, "01013 generated trigger event");
            Equal("target_has_status:dao_wen", inamonSchedule.Condition,
                "01013 generated trigger condition");
            Equal("rounds", inamonSchedule.DurationKind, "01013 generated duration kind");
            Equal(2, inamonSchedule.DurationRounds ?? -1, "01013 generated duration rounds");

            ActionDefinition kaishaku = ActionCatalog.GetDefinition("01016");
            Equal(2, kaishaku.Effects.Count, "01016 effect count");
            Equal(8d, ((DamageSingleParameters)kaishaku.Effects[0].Parameters).Amount.ConstantValue,
                "01016 damage amount");
            Equal(EffectKind.Conditional, kaishaku.Effects[1].Kind, "01016 branch kind");
            ConditionalEffectParameters branch =
                (ConditionalEffectParameters)kaishaku.Effects[1].Parameters;
            Equal("target_died_from_this_attack", branch.Condition.Id, "01016 branch condition");
            Equal(2, branch.ThenEffects.Count, "01016 on-kill branch size");
            Equal(2, branch.ElseEffects.Count, "01016 on-no-kill branch size");
            Equal(CardDisposition.ReturnToDrawPileTop,
                ((SetDispositionParameters)branch.ThenEffects[0].Parameters).Disposition,
                "01016 on-kill disposition");
            Equal(0d, ((SetInstanceCostParameters)branch.ThenEffects[1].Parameters).Cost.ConstantValue,
                "01016 on-kill cost");
            Equal(CardDisposition.Discard,
                ((SetDispositionParameters)branch.ElseEffects[0].Parameters).Disposition,
                "01016 on-no-kill disposition");
            Equal(20d, ((SetInstanceCostParameters)branch.ElseEffects[1].Parameters).Cost.ConstantValue,
                "01016 on-no-kill cost");
            RuntimeActionEffectSchedule kaishakuSchedule = ActionEffectSchedules.Get("01016", 2);
            Equal("on_kill", kaishakuSchedule.Timing, "01016 generated branch timing");
            Equal("target_died_from_this_attack", kaishakuSchedule.Condition,
                "01016 generated branch condition");

            ActionDefinition flashStance = ActionCatalog.GetDefinition("01018");
            Equal(1, flashStance.Effects.Count, "01018 effect count");
            EffectUse flashTrigger = flashStance.Effects[0];
            True(flashTrigger.Metadata.TriggerEvent == TriggerType.TurnStarted, "01018 trigger event");
            Equal(EffectDurationKind.Battle, flashTrigger.Metadata.Duration.Kind, "01018 trigger duration");
            Equal(EffectIds.GenerateCards, flashTrigger.Id, "01018 effect id");
            Equal("01015", ((GenerateCardsParameters)flashTrigger.Parameters).GeneratedActionId,
                "01018 generated card");
            RuntimeActionEffectSchedule flashSchedule = ActionEffectSchedules.Get("01018", 1);
            Equal("turn_start", flashSchedule.TriggerEvent, "01018 generated trigger event");
            Equal("battle", flashSchedule.DurationKind, "01018 generated duration kind");

            ActionDefinition bladeGale = ActionCatalog.GetDefinition("01024");
            Equal(1, bladeGale.Effects.Count, "01024 effect count");
            EffectUse bladeTrigger = bladeGale.Effects[0];
            True(bladeTrigger.Metadata.TriggerEvent == TriggerType.CardPlayed, "01024 trigger event");
            Equal(EffectDurationKind.Battle, bladeTrigger.Metadata.Duration.Kind, "01024 trigger duration");
            Equal(1d, ((DamageAreaParameters)bladeTrigger.Parameters).Amount.ConstantValue,
                "01024 damage amount");
            True(bladeGale.Area != null && bladeGale.Area.CellCount == 19, "01024 area");
            Equal(RegionObstacleFilter.AttackRange, bladeGale.Area.ObstacleFilter, "01024 area filter");
            RuntimeActionEffectSchedule bladeSchedule = ActionEffectSchedules.Get("01024", 1);
            Equal("card_played", bladeSchedule.TriggerEvent, "01024 generated trigger event");

            ActionDefinition kijin = ActionCatalog.GetDefinition("01027");
            Equal(2, kijin.Effects.Count, "01027 effect count");
            Equal(5d, ((DamageSingleParameters)kijin.Effects[0].Parameters).Amount.ConstantValue,
                "01027 base damage");
            Equal(EffectKind.Repeat, kijin.Effects[1].Kind, "01027 repeat kind");
            RepeatEffectParameters repeat = (RepeatEffectParameters)kijin.Effects[1].Parameters;
            True(!repeat.Count.IsConstant, "01027 repeat count is played_cards_before");
            Equal(1, repeat.Body.Count, "01027 repeat body size");
            Equal(3d, ((DamageSingleParameters)repeat.Body[0].Parameters).Amount.ConstantValue,
                "01027 repeated damage");
            RuntimeActionEffectSchedule kijinSchedule = ActionEffectSchedules.Get("01027", 2);
            True(kijinSchedule.Repeat, "01027 generated repeat flag");
            Equal("played_cards_before", kijinSchedule.RepeatCountFormula,
                "01027 generated repeat formula");
            True(kijinSchedule.EachRepeatIsSegment, "01027 generated segment flag");
        }

        private static void FinalCardDefinitions()
        {
            ActionDefinition slashGale = ActionCatalog.GetDefinition("01003");
            Equal(CardCostKind.X, slashGale.CostKind, "01003 cost kind");
            Equal(2, slashGale.Range, "01003 range");
            True(slashGale.Area != null && slashGale.Area.CellCount == 19, "01003 area");
            Equal(EffectIds.DamageArea, slashGale.Effects[0].Id, "01003 effect id");
            True(!((DamageAreaParameters)slashGale.Effects[0].Parameters).Amount.IsConstant,
                "01003 damage uses X");

            ActionDefinition kamaitachi = ActionCatalog.GetDefinition("01006");
            Equal(1, kamaitachi.Effects.Count, "01006 effect count");
            AddCostModifierParameters kamaitachiCost =
                (AddCostModifierParameters)kamaitachi.Effects[0].Parameters;
            Equal(CostModifierKind.Percent, kamaitachiCost.Kind, "01006 cost modifier kind");
            Equal(-20d, kamaitachiCost.Value.ConstantValue, "01006 cost modifier value");

            ActionDefinition placeDecoy = ActionCatalog.GetDefinition("01008");
            Equal(TargetMode.Cell, placeDecoy.TargetMode, "01008 target mode");
            Equal(2, placeDecoy.Range, "01008 range");
            SummonUnitParameters decoy =
                (SummonUnitParameters)placeDecoy.Effects[0].Parameters;
            Equal(UnitKind.Decoy, decoy.Template.Kind, "01008 summon kind");
            Equal(Team.Player, decoy.Template.Team, "01008 summon team");
            Equal(1, decoy.Template.MaxHp, "01008 summon HP");
            True(decoy.Template.Taunt, "01008 summon taunt");
            Equal(2, decoy.Template.TauntRadius, "01008 summon taunt radius");
            Equal(2, decoy.Template.DurationRounds, "01008 summon duration");

            ActionDefinition kesagiri = ActionCatalog.GetDefinition("01010");
            Equal(3, kesagiri.Effects.Count, "01010 effect count");
            Equal(EffectIds.MovePath, kesagiri.Effects[0].Id, "01010 first move");
            Equal(1, ((MovePathParameters)kesagiri.Effects[0].Parameters).MaxSteps, "01010 first move steps");
            Equal(5d, ((DamageSingleParameters)kesagiri.Effects[1].Parameters).Amount.ConstantValue,
                "01010 damage");
            Equal(EffectIds.MovePath, kesagiri.Effects[2].Id, "01010 second move");
            Equal(1, ((MovePathParameters)kesagiri.Effects[2].Parameters).MaxSteps, "01010 second move steps");

            ActionDefinition sianweistan = ActionCatalog.GetDefinition("01012");
            Equal(2, sianweistan.Effects.Count, "01012 effect count");
            Equal(CostModifierKind.SetToZero,
                ((AddCostModifierParameters)sianweistan.Effects[0].Parameters).Kind,
                "01012 cost modifier kind");
            Equal(EffectIds.BlockDraw, sianweistan.Effects[1].Id, "01012 block draw");

            ActionDefinition senchigarasu = ActionCatalog.GetDefinition("01019");
            Equal(TargetMode.Cell, senchigarasu.TargetMode, "01019 target mode");
            Equal(0, senchigarasu.Range, "01019 range fallback");
            True(senchigarasu.RangeFormula != null, "01019 range formula");
            Equal(1, senchigarasu.RangeFormula.Multiplier, "01019 range multiplier");
            Equal(0, senchigarasu.RangeFormula.Offset, "01019 range offset");
            ExhaustSelectedHandCardsParameters selection =
                (ExhaustSelectedHandCardsParameters)senchigarasu.Effects[0].Parameters;
            Equal("x", selection.CountVariable, "01019 selection count variable");
            Equal(1, selection.MinimumCount, "01019 minimum selection");
            Equal(-1, selection.MaximumCount, "01019 maximum selection");
            True(((TeleportParameters)senchigarasu.Effects[1].Parameters).UseTargetCell,
                "01019 teleports to target cell");

            ActionDefinition kyomuTokai = ActionCatalog.GetDefinition("01025");
            Equal(PlayRestrictionKind.DrawPileEmpty, kyomuTokai.PlayRestriction,
                "01025 play restriction");
            Equal(TargetMode.Self, kyomuTokai.TargetMode, "01025 target mode");
            True(kyomuTokai.Area != null && kyomuTokai.Area.CellCount == 127, "01025 area");
            Equal(60d, ((DamageAreaParameters)kyomuTokai.Effects[0].Parameters).Amount.ConstantValue,
                "01025 damage");
        }

        private static void EffectTypeMapIsFixedAndComplete()
        {
            Equal(42, ActionEffectTypeMap.All.Count, "effect type map covers all v0.2 effect types");
            Equal(EffectIds.DamageSingle, ActionEffectTypeMap.GetEffectId("damage_single"), "damage_single mapping");
            Equal(EffectIds.MovePath, ActionEffectTypeMap.GetEffectId("move"), "move mapping");
            Equal(EffectIds.GenerateCards, ActionEffectTypeMap.GetEffectId("generate_cards"), "generate_cards mapping");
            Equal(EffectIds.MarkCounter, ActionEffectTypeMap.GetEffectId("apply_counter_mark"), "counter mark mapping");
            Equal("draw.to_hand_size", ActionEffectTypeMap.GetEffectId("draw_to_hand_size"),
                "reserved future mapping");
            Throws<KeyNotFoundException>(
                () => ActionEffectTypeMap.GetEffectId("unknown_effect_type"),
                "unknown effect_type throws");

            string[] implemented =
            {
                "damage_single", "damage_area", "draw_cards", "discard_all_hand", "gain_time_ruler",
                "modify_cost", "block_draw", "set_disposition", "move", "teleport", "apply_status",
                "generate_cards", "apply_counter_mark", "draw_to_hand_size",
                "exhaust_hand_cards_by_tag", "exhaust_selected_hand_cards",
                "increase_counter_capacity", "move_with_damage", "refund_time_ruler",
                "set_instance_cost", "summon_unit",
                "discard_selected_hand_cards", "discard_deferred_hand_card",
                "move_away_from_target", "schedule_secondary_card", "teleport_recorded",
                "mirror_damage_type", "interrupt_move_intent", "modify_iai_splash",
                "modify_iai_behind", "modify_iai_damage", "double_counter_damage",
                "gain_iai_on_counter", "arm_next_insight_double", "play_exhausted_iai",
                "double_movement_limit", "play_when_discarded",
                "cost_zero_when_counter_marked", "cost_reduction_per_discard",
                "damage_per_insight_in_hand", "damage_area_shield_break_repeat",
                "sector_damage"
            };
            for (int i = 0; i < implemented.Length; i++)
            {
                IEffectDefinition definition;
                True(ActionCatalog.EffectRegistry.TryGet(
                        ActionEffectTypeMap.GetEffectId(implemented[i]),
                        out definition),
                    implemented[i] + " maps to an implemented primitive");
            }

            IEffectDefinition ignored;
            True(!ActionCatalog.EffectRegistry.TryGet("missing.effect", out ignored),
                "registry still rejects unknown ids");
        }

        private static void EffectPrimitivesAreSharedSingletons()
        {
            True(ActionCatalog.EffectRegistry != null, "catalog exposes an effect registry");
            Equal(
                BasicEffects.All.Count + CounterEffects.All.Count + AdvancedEffects.All.Count,
                ActionCatalog.EffectRegistry.Definitions.Count,
                "registry contains all core and counter primitives");
            True(ReferenceEquals(
                    ActionCatalog.EffectRegistry.Get(EffectIds.DamageSingle),
                    BasicEffects.DamageSingle),
                "registry returns the singleton damage definition");
            True(ReferenceEquals(
                    ActionCatalog.EffectRegistry.Get(EffectIds.MarkCounter),
                    CounterEffects.MarkCounter),
                "registry returns the singleton counter-mark definition");

            ActionDefinition strike = ActionCatalog.GetDefinition("01001");
            ActionDefinition voidStrike = ActionCatalog.GetDefinition("01002");
            ActionDefinition iai = ActionCatalog.GetDefinition("01015");
            True(ReferenceEquals(strike.Effects[0].Definition, voidStrike.Effects[0].Definition) &&
                 ReferenceEquals(strike.Effects[0].Definition, iai.Effects[0].Definition),
                "damage cards share one template even with different params");
            True(!ReferenceEquals(strike.Effects[0], voidStrike.Effects[0]),
                "each card owns its own parameterized effect use");
        }

        private static void InvalidEffectIdsAndParametersFailEarly()
        {
            Throws<KeyNotFoundException>(
                () => ActionCatalog.EffectRegistry.Get("missing.effect"),
                "unknown effect id throws");
            var badCard = new ActionDefinition { Id = "bad", Name = "bad" };
            Throws<KeyNotFoundException>(
                () => badCard.AddEffect(ActionCatalog.EffectRegistry, "missing.effect"),
                "unknown effect id fails while composing a card");
            Throws<ArgumentException>(
                () => badCard.AddEffect(BasicEffects.MovePath, new DamageSingleParameters(1, DamageType.Normal)),
                "parameter type mismatch fails at composition");
            Throws<ArgumentOutOfRangeException>(
                () => new DamageSingleParameters(-1, DamageType.Normal),
                "negative damage fails early");
            Throws<ArgumentException>(
                () => new GenerateCardsParameters("", 1, CardZone.Hand),
                "empty generated action id fails early");
            Throws<ArgumentOutOfRangeException>(
                () => new GenerateCardsParameters("01015", 1, CardZone.None),
                "invalid generation destination fails early");
            Equal(0, badCard.Effects.Count, "failed compositions do not add effects");
        }

        private static void GeneratedCardsReferenceSharedDefinitions()
        {
            ActionDefinition nakato = ActionCatalog.GetDefinition("01014");
            Equal(EffectKind.GenerateCards, nakato.Effects[0].Kind, "01014 generate effect");
            True(ReferenceEquals(BasicEffects.GenerateCards, nakato.Effects[0].Definition),
                "01014 uses the shared generate primitive");
            GenerateCardsParameters generateIai = (GenerateCardsParameters)nakato.Effects[0].Parameters;
            Equal("01015", generateIai.GeneratedActionId, "01014 generated action id");
            Equal(3d, generateIai.Count.ConstantValue, "01014 generate count");

            ActionDefinition kanpaku = ActionCatalog.GetDefinition("01028");
            Equal(EffectKind.GenerateCards, kanpaku.Effects[0].Kind, "01028 generate effect");
            True(ReferenceEquals(nakato.Effects[0].Definition, kanpaku.Effects[0].Definition),
                "01014 and 01028 share the generate primitive");
            GenerateCardsParameters generateMikiri = (GenerateCardsParameters)kanpaku.Effects[0].Parameters;
            Equal("01005", generateMikiri.GeneratedActionId, "01028 generated action id");
            Equal(2d, generateMikiri.Count.ConstantValue, "01028 generate count");
        }

        private static void GeneratedCardsResolveByActionIdAndFailExplicitly()
        {
            BattleUnit player;
            BattleUnit enemy;
            BattleEngine engine = CreateBattle(out player, out enemy, false);
            ActionInstance nakato = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01014"), CardZone.Hand);
            int handCount = engine.Cards.Hand.Count;
            int timeRuler = engine.TimeRuler.Current;
            Throws<BattleRuleException>(
                () => engine.PlayCard(nakato.InstanceId),
                "generation without a resolver fails explicitly");
            True(nakato.Zone == CardZone.Hand && engine.Cards.Hand.Count == handCount,
                "failed preflight does not remove the card");
            Equal(timeRuler, engine.TimeRuler.Current, "failed preflight does not spend time");
            Equal(0, CountCards(engine, "01015"), "failed preflight generates nothing");

            engine.SetActionDefinitionResolver(ActionCatalogDefinitionResolver.Instance);
            engine.PlayCard(nakato.InstanceId);
            Equal(3, CountCards(engine, "01015"), "resolver-backed generation creates 3 iai");
            True(ReferenceEquals(
                    FindCard(engine, "01015").Definition,
                    ActionCatalog.GetDefinition("01015")),
                "generated cards share the catalog definition");
        }

        private static void PlayStrikeAndVoidStrike()
        {
            BattleUnit player;
            BattleUnit enemy;
            BattleEngine engine = CreateBattle(out player, out enemy);
            engine.TimeRuler.Set(100);

            ActionInstance strike = engine.Cards.CreateCardInZone(ActionCatalog.GetDefinition("01001"), CardZone.Hand);
            engine.PlayCard(strike.InstanceId, new ActionPlayRequest { TargetUnitId = enemy.Id });
            Equal(17, enemy.Hp, "strike should deal 6 EMP base (3 body damage)");

            ActionInstance voidStrike = engine.Cards.CreateCardInZone(ActionCatalog.GetDefinition("01002"), CardZone.Hand);
            engine.PlayCard(voidStrike.InstanceId, new ActionPlayRequest { TargetUnitId = enemy.Id });
            Equal(11, enemy.Hp, "void strike should deal 6 normal damage");
        }

        private static void PlayEvade()
        {
            BattleUnit player;
            BattleUnit enemy;
            BattleEngine engine = CreateBattle(out player, out enemy);

            int destination = CellIdAt(engine.Map, 0, -2);
            ActionInstance evade = engine.Cards.CreateCardInZone(ActionCatalog.GetDefinition("01009"), CardZone.Hand);
            engine.PlayCard(evade.InstanceId, new ActionPlayRequest
            {
                MovePath = new List<int>
                {
                    CellIdAt(engine.Map, 0, -1),
                    destination,
                }
            });
            Equal(destination, player.CellId, "evade should move up to 2 cells");
        }

        private static void PlayGenerateActions()
        {
            BattleUnit player;
            BattleUnit enemy;
            BattleEngine engine = CreateBattle(out player, out enemy);
            engine.TimeRuler.Set(100);

            ActionInstance nakato = engine.Cards.CreateCardInZone(ActionCatalog.GetDefinition("01014"), CardZone.Hand);
            engine.PlayCard(nakato.InstanceId);
            Equal(3, CountCards(engine, "01015"), "01014 should generate 3 iai");

            engine.TimeRuler.Set(100);
            ActionInstance kanpaku = engine.Cards.CreateCardInZone(ActionCatalog.GetDefinition("01028"), CardZone.Hand);
            engine.PlayCard(kanpaku.InstanceId);
            Equal(2, CountCards(engine, "01005"), "01028 should generate 2 mikiri");

            ActionInstance iai = FindCard(engine, "01015");
            engine.PlayCard(iai.InstanceId, new ActionPlayRequest { TargetUnitId = enemy.Id });
            Equal(16, enemy.Hp, "iai should deal 4 normal damage");
        }

        private static void PlayNewCompositeCards()
        {
            BattleUnit player;
            BattleUnit enemy;
            BattleEngine engine = CreateBattle(out player, out enemy);

            ActionInstance grenade = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01004"), CardZone.Hand);
            engine.PlayCard(grenade.InstanceId, new ActionPlayRequest { TargetCellId = enemy.CellId });
            Equal(18, enemy.Hp, "01004 should deal 4 EMP as 2 body damage in its area");

            engine = CreateBattle(out player, out enemy);
            engine.Cards.CreateCardInZone(ActionCatalog.GetDefinition("01015"), CardZone.Hand);
            engine.Cards.CreateCardInZone(ActionCatalog.GetDefinition("01015"), CardZone.Hand);
            engine.Cards.CreateCardInZone(ActionCatalog.GetDefinition("01001"), CardZone.Hand);
            ActionInstance tacticalRebuild = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01017"), CardZone.Hand);
            engine.PlayCard(tacticalRebuild.InstanceId);
            Equal(3, engine.Cards.Hand.Count, "01017 should draw as many cards as it discarded");
            Equal(3, CountCards(engine, "01015") + CountCards(engine, "01001"),
                "01017 should redraw the discarded hand");

            engine = CreateBattle(out player, out enemy);
            engine.Cards.CreateCardInZone(ActionCatalog.GetDefinition("01015"), CardZone.Hand);
            engine.Cards.CreateCardInZone(ActionCatalog.GetDefinition("01015"), CardZone.Hand);
            engine.Cards.CreateCardInZone(ActionCatalog.GetDefinition("01001"), CardZone.Hand);
            ActionInstance sasameyuki = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01021"), CardZone.Hand);
            engine.PlayCard(sasameyuki.InstanceId, new ActionPlayRequest { TargetCellId = enemy.CellId });
            Equal(14, enemy.Hp, "01021 should deal 3 damage per exhausted iai");
            Equal(2, engine.Cards.ExhaustPile.Count, "01021 should exhaust the iai cards");
            Equal(1, engine.Cards.Hand.Count, "01021 should leave the non-iai hand card");
            Equal(1, CountCards(engine, "01001"), "01021 should not exhaust unrelated hand cards");
        }

        private static void PlayTriggerCardCompositions()
        {
            BattleUnit player;
            BattleUnit enemy;
            BattleEngine engine = CreateBattle(out player, out enemy);

            ActionInstance inamon = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01013"), CardZone.Hand);
            ActionInstance markedStrike = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01001"), CardZone.Hand);
            engine.PlayCard(inamon.InstanceId, new ActionPlayRequest { TargetUnitId = enemy.Id });
            True(enemy.HasStatus("dao_wen"), "01013 should mark its target");
            engine.PlayCard(markedStrike.InstanceId, new ActionPlayRequest { TargetUnitId = enemy.Id });
            Equal(12, engine.TimeRuler.Current, "01013 should refund 2 after the marked target is targeted");

            engine = CreateBattle(out player, out enemy);
            ActionInstance kaishaku = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01016"), CardZone.Hand);
            engine.PlayCard(kaishaku.InstanceId, new ActionPlayRequest { TargetUnitId = enemy.Id });
            Equal(12, enemy.Hp, "01016 should deal 8 damage");
            Equal(CardZone.Discard, kaishaku.Zone, "01016 should be discarded when the target survives");
            Equal(20, kaishaku.InstanceCostOverride ?? -1, "01016 on-no-kill cost override");

            engine = CreateBattle(out player, out enemy);
            BattleUnit lowEnemy = engine.AddEnemy(
                "low_enemy", 8, 0, 1, CellIdAt(engine.Map, 2, 0));
            ActionInstance lethalKaishaku = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01016"), CardZone.Hand);
            engine.PlayCard(lethalKaishaku.InstanceId, new ActionPlayRequest { TargetUnitId = lowEnemy.Id });
            True(!lowEnemy.IsAlive, "01016 should kill the low-HP target");
            Equal(CardZone.Draw, lethalKaishaku.Zone, "01016 should return to the draw pile on a kill");
            Equal(lethalKaishaku.InstanceId, engine.Cards.DrawPile[0].InstanceId,
                "01016 should return to the top of the draw pile");
            Equal(0, lethalKaishaku.InstanceCostOverride ?? -1, "01016 on-kill cost override");

            engine = CreateBattle(out player, out enemy);
            ActionInstance flashStance = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01018"), CardZone.Hand);
            engine.PlayCard(flashStance.InstanceId);
            engine.EndPlayerTurn();
            Equal(1, CountCards(engine, "01015"), "01018 should generate an iai at the next turn start");

            engine = CreateBattle(out player, out enemy);
            ActionInstance bladeGale = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01024"), CardZone.Hand);
            ActionInstance followUp = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01015"), CardZone.Hand);
            engine.PlayCard(bladeGale.InstanceId);
            engine.PlayCard(followUp.InstanceId, new ActionPlayRequest { TargetUnitId = enemy.Id });
            Equal(15, enemy.Hp, "01024 should deal 1 area damage before the following card resolves");

            engine = CreateBattle(out player, out enemy);
            ActionInstance warmup = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01015"), CardZone.Hand);
            ActionInstance kijin = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01027"), CardZone.Hand);
            engine.PlayCard(warmup.InstanceId, new ActionPlayRequest { TargetUnitId = enemy.Id });
            engine.PlayCard(kijin.InstanceId, new ActionPlayRequest { TargetUnitId = enemy.Id });
            Equal(8, enemy.Hp, "01027 should deal 5 plus 3 per card played before it");
        }

        private static void PlayFinalCardCompositions()
        {
            BattleUnit player;
            BattleUnit enemy;
            BattleEngine engine = CreateBattle(out player, out enemy);

            ActionInstance slashGale = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01003"), CardZone.Hand);
            engine.PlayCard(slashGale.InstanceId, new ActionPlayRequest { TargetCellId = enemy.CellId });
            Equal(8, enemy.Hp, "01003 should deal floor(X / 4) normal damage");

            engine = CreateBattle(out player, out enemy);
            engine.TimeRuler.Set(100);
            ActionInstance kamaitachi = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01006"), CardZone.Hand);
            ActionInstance discountedStrike = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01001"), CardZone.Hand);
            engine.PlayCard(kamaitachi.InstanceId);
            Equal(12, engine.CalculateCost(discountedStrike), "01006 should reduce later card costs by 20%");
            engine.PlayCard(discountedStrike.InstanceId, new ActionPlayRequest { TargetUnitId = enemy.Id });
            Equal(73, engine.TimeRuler.Current, "01006 cost and the following discounted strike");

            engine = CreateBattle(out player, out enemy);
            engine.TimeRuler.Set(100);
            ActionInstance sianweistan = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01012"), CardZone.Hand);
            ActionInstance zeroedStrike = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01001"), CardZone.Hand);
            engine.PlayCard(sianweistan.InstanceId);
            True(engine.TurnState.DrawBlockedThisTurn, "01012 should block drawing for the turn");
            Equal(0, engine.CalculateCost(zeroedStrike), "01012 should zero later card costs");

            engine = CreateBattle(out player, out enemy);
            ActionInstance placeDecoy = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01008"), CardZone.Hand);
            engine.PlayCard(placeDecoy.InstanceId,
                new ActionPlayRequest { TargetCellId = CellIdAt(engine.Map, 2, 0) });
            BattleUnit decoy = null;
            for (int i = 0; i < engine.Units.Count; i++)
            {
                if (engine.Units[i].Kind == UnitKind.Decoy)
                {
                    decoy = engine.Units[i];
                    break;
                }
            }
            True(decoy != null, "01008 should summon a decoy");
            Equal(1, decoy.MaxHp, "01008 decoy HP");
            Equal(1, decoy.Hp, "01008 decoy current HP");
            Equal(0, decoy.Shield, "01008 decoy shield");
            Equal(0, decoy.Speed, "01008 decoy speed");
            True(decoy.HasStatus("taunt"), "01008 decoy should have taunt");
            Equal(2, decoy.GetStatusStacks("taunt"), "01008 decoy taunt radius");

            engine = CreateBattle(out player, out enemy);
            int startCell = player.CellId;
            ActionInstance kesagiri = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01010"), CardZone.Hand);
            engine.PlayCard(kesagiri.InstanceId, new ActionPlayRequest
            {
                TargetUnitId = enemy.Id,
                MovePath = new List<int>
                {
                    CellIdAt(engine.Map, -1, 0),
                    startCell,
                }
            });
            Equal(15, enemy.Hp, "01010 should deal 5 damage between its two moves");
            Equal(startCell, player.CellId, "01010 should move out and back");

            engine = CreateBattle(out player, out enemy);
            int teleportCell = CellIdAt(engine.Map, 3, 0);
            ActionInstance selectOne = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01001"), CardZone.Hand);
            ActionInstance selectTwo = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01001"), CardZone.Hand);
            ActionInstance selectThree = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01001"), CardZone.Hand);
            ActionInstance senchigarasu = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01019"), CardZone.Hand);
            engine.PlayCard(senchigarasu.InstanceId, new ActionPlayRequest
            {
                TargetCellId = teleportCell,
                SelectedCardIds = new List<int>
                {
                    selectOne.InstanceId,
                    selectTwo.InstanceId,
                    selectThree.InstanceId,
                }
            });
            Equal(teleportCell, player.CellId, "01019 should teleport to a cell within x range");
            Equal(3, engine.Cards.ExhaustPile.Count, "01019 should exhaust the selected hand cards");

            engine = CreateBattle(out player, out enemy);
            ActionInstance kyomuTokai = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01025"), CardZone.Hand);
            engine.PlayCard(kyomuTokai.InstanceId);
            True(!enemy.IsAlive, "01025 should deal 60 area damage when the draw pile is empty");

            engine = CreateBattle(out player, out enemy);
            engine.Cards.CreateCardInDrawPile(ActionCatalog.GetDefinition("01001"));
            ActionInstance blockedKyomuTokai = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01025"), CardZone.Hand);
            Throws<BattleRuleException>(
                () => engine.PlayCard(blockedKyomuTokai.InstanceId),
                "01025 should require an empty draw pile");
        }

        private static void PlayMikiriMarksSelectedCard()
        {
            BattleUnit player;
            BattleUnit enemy;
            BattleEngine engine = CreateBattle(out player, out enemy);
            var counter = new CounterModule(engine, 1);

            ActionInstance target = engine.Cards.CreateCardInZone(ActionCatalog.GetDefinition("01001"), CardZone.Hand);
            ActionInstance mikiri = engine.Cards.CreateCardInZone(ActionCatalog.GetDefinition("01005"), CardZone.Hand);
            engine.PlayCard(mikiri.InstanceId, new ActionPlayRequest
            {
                SelectedCardIds = new List<int> { target.InstanceId }
            });
            True(counter.IsMarked(target), "01005 should mark the selected hand card");
        }

        private static void PlayMikiriAutoSelectsFirstLegalCard()
        {
            BattleUnit player;
            BattleUnit enemy;
            BattleEngine engine = CreateBattle(out player, out enemy);
            var counter = new CounterModule(engine, 1);

            ActionInstance alreadyMarked = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01001"), CardZone.Hand);
            ActionInstance legalTarget = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01002"), CardZone.Hand);
            ActionInstance mikiri = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01005"), CardZone.Hand);
            True(counter.MarkForCounter(alreadyMarked), "pre-marked card setup");

            engine.PlayCard(mikiri.InstanceId);

            True(counter.IsMarked(alreadyMarked), "already marked card stays marked");
            True(counter.IsMarked(legalTarget), "auto-selection skips marked cards and marks the next legal card");
        }

        private static void CounterMarkPrimitiveHonorsAutoSelectParameter()
        {
            BattleUnit player;
            BattleUnit enemy;
            BattleEngine engine = CreateBattle(out player, out enemy);
            var counter = new CounterModule(engine, 1);
            ActionDefinition manualMark = new ActionDefinition
            {
                Id = "manual_counter_mark",
                Name = "manual_counter_mark",
                Category = ActionCategory.Insight,
                BaseCost = 0,
                TargetMode = TargetMode.Self
            };
            manualMark.AddEffect(CounterEffects.MarkCounter, new MarkCounterParameters(false));

            ActionInstance target = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01001"), CardZone.Hand);
            ActionInstance first = engine.Cards.CreateCardInZone(manualMark, CardZone.Hand);
            engine.PlayCard(first.InstanceId);
            True(!counter.IsMarked(target), "autoSelectIfNone=false does not auto-pick a hand card");

            ActionInstance second = engine.Cards.CreateCardInZone(manualMark, CardZone.Hand);
            engine.PlayCard(second.InstanceId, new ActionPlayRequest
            {
                SelectedCardIds = new List<int> { target.InstanceId }
            });
            True(counter.IsMarked(target), "explicit selection still marks the chosen card");
        }

        private static BattleEngine CreateBattle(
            out BattleUnit player,
            out BattleUnit enemy,
            bool registerResolver = true)
        {
            var map = new HexMap("catalog_test", "Catalog Test", 1);
            foreach (HexCoord coord in HexMath.GetDisk(HexCoord.Origin, 3))
            {
                map.AddCell(coord);
            }
            var engine = new BattleEngine(map);
            player = engine.AddPlayer("test_hero", 50, 0, CellIdAt(map, 0, 0));
            enemy = engine.AddEnemy("test_enemy", 20, 0, 1, CellIdAt(map, 1, 0));
            if (registerResolver)
            {
                engine.SetActionDefinitionResolver(ActionCatalogDefinitionResolver.Instance);
            }
            engine.StartBattle();
            return engine;
        }

        private static int CellIdAt(HexMap map, int q, int r)
        {
            HexCell cell;
            if (!map.TryGetCellAt(new HexCoord(q, r), 0, out cell))
            {
                throw new InvalidOperationException("Missing test map cell (" + q + ", " + r + ").");
            }
            return cell.Id;
        }

        private static int CountCards(BattleEngine engine, string definitionId)
        {
            int count = 0;
            for (int i = 0; i < engine.Cards.Hand.Count; i++)
            {
                if (engine.Cards.Hand[i].Definition.Id == definitionId)
                {
                    count++;
                }
            }
            return count;
        }

        private static ActionInstance FindCard(BattleEngine engine, string definitionId)
        {
            for (int i = 0; i < engine.Cards.Hand.Count; i++)
            {
                if (engine.Cards.Hand[i].Definition.Id == definitionId)
                {
                    return engine.Cards.Hand[i];
                }
            }
            throw new InvalidOperationException("Missing hand card " + definitionId + ".");
        }

        private static void True(bool condition, string message)
        {
            if (!condition)
            {
                throw new Exception(message);
            }
        }

        private static void Equal<T>(T expected, T actual, string message)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
            {
                throw new Exception(message + ": expected <" + expected + "> but got <" + actual + ">");
            }
        }

        private static void SequenceEqual<T>(IEnumerable<T> expected, IEnumerable<T> actual, string message)
        {
            var left = new List<T>(expected);
            var right = new List<T>(actual);
            if (left.Count != right.Count)
            {
                throw new Exception(message + ": count " + left.Count + " != " + right.Count);
            }
            for (int i = 0; i < left.Count; i++)
            {
                if (!EqualityComparer<T>.Default.Equals(left[i], right[i]))
                {
                    throw new Exception(message + ": item " + i + " differs");
                }
            }
        }

        private static void Throws<TException>(Action action, string message) where TException : Exception
        {
            try
            {
                action();
            }
            catch (TException)
            {
                return;
            }
            catch (Exception other)
            {
                throw new Exception(message + ": expected " + typeof(TException).Name + " but got " + other.GetType().Name);
            }
            throw new Exception(message + ": expected " + typeof(TException).Name);
        }
    }
}
