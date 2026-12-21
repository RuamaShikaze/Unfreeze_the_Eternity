using System.Collections.Generic;
using Unfreeze.Eternity.Battle;
using Unfreeze.Eternity.Battle.Characters;
using Unfreeze.Eternity.Map;
using Unfreeze.Eternity.Map.Regions;

namespace Unfreeze.Eternity.Battle.Unity
{
    /// <summary>
    /// TEMPORARY debug content for trying the combat core in Unity. Card names, costs and effects
    /// here are placeholders, not card design; the card-design/content session should replace
    /// this with real ActionDefinition data. The definitions only demonstrate how to assemble
    /// per-card timing from shared effect primitives.
    /// </summary>
    public static class DebugBattleContent
    {
        public const string StrikeId = "debug_strike";
        public const string EmpId = "debug_emp";
        public const string MoveId = "debug_move";
        public const string MarkId = "debug_mark";
        public const string HasteId = "debug_haste";
        public const string DrawId = "debug_draw";

        public static List<ActionDefinition> BuildDebugDeck()
        {
            var deck = new List<ActionDefinition>();
            for (int i = 0; i < 2; i++)
            {
                deck.Add(BuildStrike());
            }
            deck.Add(BuildEmp());
            deck.Add(BuildMove());
            deck.Add(BuildMark());
            deck.Add(BuildStrike());
            deck.Add(BuildEmp());
            deck.Add(BuildMove());
            deck.Add(BuildHaste());
            deck.Add(BuildDraw());
            return deck;
        }

        public static ActionDefinition BuildStrike()
        {
            var definition = new ActionDefinition
            {
                Id = StrikeId,
                Name = "打击（调试）",
                Category = ActionCategory.Attack,
                BaseCost = 15,
                TargetMode = TargetMode.SingleEnemy,
                Range = 8
            };
            definition.AddEffect(
                BasicEffects.DamageSingle,
                new DamageSingleParameters(6, DamageType.Normal));
            return definition;
        }

        public static ActionDefinition BuildEmp()
        {
            var definition = new ActionDefinition
            {
                Id = EmpId,
                Name = "绝空（调试）",
                Category = ActionCategory.Attack,
                BaseCost = 15,
                TargetMode = TargetMode.SingleEnemy,
                Range = 8
            };
            definition.AddEffect(
                BasicEffects.DamageSingle,
                new DamageSingleParameters(6, DamageType.Emp));
            return definition;
        }

        public static ActionDefinition BuildMove()
        {
            var definition = new ActionDefinition
            {
                Id = MoveId,
                Name = "行走（调试）",
                Category = ActionCategory.Insight,
                BaseCost = 10,
                TargetMode = TargetMode.Self
            };
            definition.AddEffect(BasicEffects.MovePath, new MovePathParameters(2));
            return definition;
        }

        public static ActionDefinition BuildMark()
        {
            var definition = new ActionDefinition
            {
                Id = MarkId,
                Name = "见切（调试）",
                Category = ActionCategory.Insight,
                BaseCost = 0,
                TargetMode = TargetMode.Self
            };
            definition.AddEffect(CounterEffects.MarkCounter, new MarkCounterParameters());
            return definition;
        }

        public static ActionDefinition BuildHaste()
        {
            var definition = new ActionDefinition
            {
                Id = HasteId,
                Name = "镰鼬（调试）",
                Category = ActionCategory.Insight,
                BaseCost = 15,
                TargetMode = TargetMode.Self
            };
            definition.AddEffect(
                BasicEffects.AddCostModifier,
                new AddCostModifierParameters(CostModifierKind.Percent, -20, "镰鼬（调试）"));
            return definition;
        }

        public static ActionDefinition BuildDraw()
        {
            var definition = new ActionDefinition
            {
                Id = DrawId,
                Name = "踏风（调试）",
                Category = ActionCategory.Insight,
                BaseCost = 10,
                TargetMode = TargetMode.Self
            };
            definition.AddEffect(BasicEffects.DrawCards, new DrawCardsParameters(2));
            definition.AddEffect(BasicEffects.GainTimeRuler, new GainTimeRulerParameters(20));
            return definition;
        }

        public static RegionDefinition BuildDebugAttackRegion()
        {
            var region = new RegionDefinition("debug_enemy_attack", "Debug enemy attack");
            foreach (HexCoord coord in HexMath.GetDisk(HexCoord.Origin, 1))
            {
                RegionCellData cell = region.AddCell(coord);
                cell.AddValue(4);
            }
            return region;
        }
    }
}
