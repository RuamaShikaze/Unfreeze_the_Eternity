using System;
using System.Collections.Generic;
using Unfreeze.Eternity.Battle;

namespace Unfreeze.Eternity.Cards
{
    public static partial class ActionCatalog
    {
        private static void AddNewCardDefinitions(
            Dictionary<string, ActionDefinition> definitions,
            EffectRegistry registry,
            IReadOnlyDictionary<string, RuntimeActionInfo> infos)
        {
            ActionDefinition tsubame = CreateBaseDefinition(RequireInfo(infos, "01030"));
            tsubame.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("damage_single"),
                new DamageSingleParameters(9, DamageType.Normal));
            tsubame.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("move_away_from_target"),
                new MoveAwayFromTargetParameters(2));
            tsubame.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("schedule_secondary_card"),
                new ScheduleSecondaryCardParameters("01031", 1));
            definitions.Add("01030", tsubame);

            ActionDefinition tsubameNidan = CreateBaseDefinition(RequireInfo(infos, "01031"));
            tsubameNidan.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("teleport_recorded"));
            tsubameNidan.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("damage_area"),
                new DamageAreaParameters(5, DamageType.Normal, Team.Enemy, true));
            definitions.Add("01031", tsubameNidan);

            ActionDefinition nitenichiryu = CreateBaseDefinition(RequireInfo(infos, "01032"));
            nitenichiryu.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("mirror_damage_type"));
            definitions.Add("01032", nitenichiryu);

            ActionDefinition mumyo = CreateBaseDefinition(RequireInfo(infos, "01033"));
            mumyo.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("interrupt_move_intent"),
                new InterruptMoveIntentParameters(5));
            definitions.Add("01033", mumyo);

            ActionDefinition tsukikage = CreateBaseDefinition(RequireInfo(infos, "01034"));
            tsukikage.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("modify_iai_splash"),
                new IaiSplashParameters(2));
            tsukikage.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("generate_cards"),
                new GenerateCardsParameters("01015", 3, CardZone.Hand));
            definitions.Add("01034", tsukikage);

            ActionDefinition hien = CreateBaseDefinition(RequireInfo(infos, "01035"));
            hien.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("modify_iai_behind"));
            definitions.Add("01035", hien);

            ActionDefinition washio = CreateBaseDefinition(RequireInfo(infos, "01036"));
            washio.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("modify_iai_damage"),
                new IaiDamageBonusParameters(4));
            definitions.Add("01036", washio);

            ActionDefinition tenshin = CreateBaseDefinition(RequireInfo(infos, "01037"));
            tenshin.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("discard_selected_hand_cards"),
                new DiscardSelectedHandCardsParameters(2, 2));
            tenshin.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("generate_cards"),
                new GenerateCardsParameters("01015", 2, CardZone.Hand));
            definitions.Add("01037", tenshin);

            ActionDefinition yomikiri = CreateBaseDefinition(RequireInfo(infos, "01038"));
            yomikiri.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("gain_iai_on_counter"));
            definitions.Add("01038", yomikiri);

            ActionDefinition zanshin = CreateBaseDefinition(RequireInfo(infos, "01039"));
            zanshin.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("damage_single"),
                new DamageSingleParameters(10, DamageType.Normal));
            zanshin.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("generate_cards"),
                new GenerateCardsParameters("01005", 1, CardZone.Hand),
                ActionEffectSchedules.ResolveMetadata("01039", 2));
            definitions.Add("01039", zanshin);

            ActionDefinition tsukuyomi = CreateBaseDefinition(RequireInfo(infos, "01040"));
            tsukuyomi.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("double_counter_damage"));
            definitions.Add("01040", tsukuyomi);

            ActionDefinition kurumagaeshi = CreateBaseDefinition(RequireInfo(infos, "01041"));
            kurumagaeshi.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("damage_single"),
                new DamageSingleParameters(3, DamageType.Normal));
            kurumagaeshi.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("generate_cards"),
                new GenerateCardsParameters("01005", 1, CardZone.Hand));
            definitions.Add("01041", kurumagaeshi);

            ActionDefinition kagebashiri = CreateBaseDefinition(RequireInfo(infos, "01042"));
            kagebashiri.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("move"),
                new MovePathParameters(3));
            kagebashiri.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("discard_deferred_hand_card"),
                new DiscardDeferredHandCardParameters(1));
            definitions.Add("01042", kagebashiri);

            ActionDefinition echo = CreateBaseDefinition(RequireInfo(infos, "01043"));
            echo.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("arm_next_insight_double"));
            definitions.Add("01043", echo);

            ActionDefinition setsuna = CreateBaseDefinition(RequireInfo(infos, "01044"));
            setsuna.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("play_exhausted_iai"));
            definitions.Add("01044", setsuna);

            ActionDefinition watagawa = CreateBaseDefinition(RequireInfo(infos, "01045"));
            watagawa.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("draw_cards"),
                new DrawCardsParameters(1),
                ActionEffectSchedules.ResolveMetadata("01045", 1));
            watagawa.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("discard_deferred_hand_card"),
                new DiscardDeferredHandCardParameters(1),
                ActionEffectSchedules.ResolveMetadata("01045", 2));
            definitions.Add("01045", watagawa);

            ActionDefinition muso = CreateBaseDefinition(RequireInfo(infos, "01046"));
            muso.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("double_movement_limit"));
            definitions.Add("01046", muso);

            ActionDefinition chosoku = CreateBaseDefinition(RequireInfo(infos, "01047"));
            chosoku.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("gain_time_ruler"),
                new GainTimeRulerParameters(20));
            chosoku.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("play_when_discarded"));
            chosoku.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("cost_zero_when_counter_marked"));
            definitions.Add("01047", chosoku);

            ActionDefinition shingan = CreateBaseDefinition(RequireInfo(infos, "01048"));
            shingan.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("draw_cards"),
                new DrawCardsParameters(2));
            shingan.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("play_when_discarded"));
            shingan.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("cost_zero_when_counter_marked"));
            definitions.Add("01048", shingan);

            ActionDefinition gotofu = CreateBaseDefinition(RequireInfo(infos, "01049"));
            gotofu.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("cost_reduction_per_discard"),
                new CostReductionPerDiscardParameters(15));
            var gotofuArea = new EffectUse(
                registry.Get(ActionEffectTypeMap.GetEffectId("damage_area")),
                new DamageAreaParameters(7, DamageType.Normal));
            gotofu.AddEffect(
                BasicEffects.Repeat,
                new RepeatEffectParameters(ValueExpression.Constant(3), new[] { gotofuArea }));
            definitions.Add("01049", gotofu);

            ActionDefinition utsusemi = CreateBaseDefinition(RequireInfo(infos, "01050"));
            utsusemi.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("move"),
                new MovePathParameters(1));
            utsusemi.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("draw_cards"),
                new DrawCardsParameters(2));
            definitions.Add("01050", utsusemi);

            ActionDefinition oscillation = CreateBaseDefinition(RequireInfo(infos, "01051"));
            oscillation.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("damage_area_shield_break_repeat"),
                new DamageAreaShieldBreakRepeatParameters(6, DamageType.Emp));
            definitions.Add("01051", oscillation);

            ActionDefinition beamShock = CreateBaseDefinition(RequireInfo(infos, "01052"));
            beamShock.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("damage_per_insight_in_hand"),
                new DamagePerInsightInHandParameters(5, DamageType.Emp));
            definitions.Add("01052", beamShock);

            ActionDefinition nfcTag = CreateBaseDefinition(RequireInfo(infos, "01053"));
            nfcTag.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("damage_single"),
                new DamageSingleParameters(2, DamageType.Emp),
                ActionEffectSchedules.ResolveMetadata("01053", 1));
            definitions.Add("01053", nfcTag);

            ActionDefinition electricalSlash = CreateBaseDefinition(RequireInfo(infos, "01054"));
            electricalSlash.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("sector_damage"),
                new SectorDamageParameters(2, 120, 5, DamageType.Emp));
            definitions.Add("01054", electricalSlash);

            ActionDefinition meikyo = CreateBaseDefinition(RequireInfo(infos, "01055"));
            meikyo.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("draw_cards"),
                new DrawCardsParameters(1));
            meikyo.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("discard_deferred_hand_card"),
                new DiscardDeferredHandCardParameters(1));
            definitions.Add("01055", meikyo);

            ActionDefinition ranko = CreateBaseDefinition(RequireInfo(infos, "01056"));
            ranko.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("draw_cards"),
                new DrawCardsParameters(3));
            ranko.AddEffect(
                registry,
                ActionEffectTypeMap.GetEffectId("discard_deferred_hand_card"),
                new DiscardDeferredHandCardParameters(1));
            definitions.Add("01056", ranko);
        }
    }
}
