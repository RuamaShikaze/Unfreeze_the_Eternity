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
    /// per-card timing from core effect instructions.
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
            definition.AddEffect(new DamageTargetInstruction(6, DamageType.Normal));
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
            definition.AddEffect(new DamageTargetInstruction(6, DamageType.Emp));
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
            definition.AddEffect(new MovePathInstruction(2));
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
            definition.AddEffect(new DelegateInstruction(delegate(EffectContext context)
            {
                CounterModule module = context.Engine.GetModule<CounterModule>();
                if (module == null)
                {
                    return;
                }
                ActionInstance chosen = null;
                if (context.Request.SelectedCardIds != null && context.Request.SelectedCardIds.Count > 0)
                {
                    for (int i = 0; i < context.Request.SelectedCardIds.Count && chosen == null; i++)
                    {
                        ActionInstance candidate;
                        if (context.Engine.Cards.TryGetCard(context.Request.SelectedCardIds[i], out candidate) &&
                            candidate.Zone == CardZone.Hand && candidate.InstanceId != context.Action.InstanceId &&
                            !candidate.HasTag(CounterModule.CounterTag))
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
                        if (hand[i].InstanceId != context.Action.InstanceId &&
                            !hand[i].HasTag(CounterModule.CounterTag))
                        {
                            chosen = hand[i];
                            break;
                        }
                    }
                }
                if (chosen != null)
                {
                    module.MarkForCounter(chosen);
                }
            }));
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
            definition.AddEffect(new AddCostModifierInstruction(CostModifierKind.Percent, -20, "镰鼬（调试）"));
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
            definition.AddEffect(new DrawCardsInstruction(2));
            definition.AddEffect(new GainTimeRulerInstruction(20));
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
