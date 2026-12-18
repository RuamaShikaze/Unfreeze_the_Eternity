using System.Collections.Generic;
using BattleCore.Tests;
using Unfreeze.Eternity.Battle;
using Unfreeze.Eternity.EnemyAI;
using Unfreeze.Eternity.Map;
using Unfreeze.Eternity.Map.Regions;

namespace EnemyAi.Tests
{
    internal static class EnemyAiTestSupport
    {
        public static EnemyAttackTemplateDefinition DiskTemplate(
            string id, int radius, int range, params double[] values)
        {
            var template = new EnemyAttackTemplateDefinition
            {
                Id = id,
                Name = id,
                Range = range,
                AttackCenter = HexCoord.Origin,
                Anchor = RegionAnchors.Target,
                ObstacleFilter = RegionObstacleFilter.None
            };
            foreach (HexCoord coord in HexMath.GetDisk(HexCoord.Origin, radius))
            {
                template.Cells.Add(new EnemyAttackCellDefinition(coord, values ?? new double[0]));
            }
            return template;
        }

        public static EnemyAttackTemplateDefinition CustomTemplate(
            string id, int range, HexCoord attackCenter, params EnemyAttackCellDefinition[] cells)
        {
            var template = new EnemyAttackTemplateDefinition
            {
                Id = id,
                Name = id,
                Range = range,
                AttackCenter = attackCenter,
                Anchor = RegionAnchors.Target,
                ObstacleFilter = RegionObstacleFilter.None
            };
            if (cells != null)
            {
                for (int i = 0; i < cells.Length; i++)
                {
                    template.Cells.Add(cells[i]);
                }
            }
            return template;
        }

        public static EnemyIntentDefinition AttackIntent(
            string id, string name, string templateId, DamageType damageType = DamageType.Normal)
        {
            var intent = new EnemyIntentDefinition { Id = id, Name = name };
            intent.Steps.Add(new EnemyIntentStepDefinition
            {
                Kind = EnemyIntentStepKind.Attack,
                AttackTemplateId = templateId,
                DamageType = damageType
            });
            return intent;
        }

        public static EnemyIntentDefinition ShieldIntent(string id, string name, double amount)
        {
            var intent = new EnemyIntentDefinition { Id = id, Name = name };
            intent.Steps.Add(new EnemyIntentStepDefinition
            {
                Kind = EnemyIntentStepKind.GainShield,
                Amount = amount,
                DurationKind = EnemyDurationKind.Battle
            });
            return intent;
        }

        public static EnemyIntentDefinition BuffIntent(string id, string name, double amount)
        {
            var intent = new EnemyIntentDefinition { Id = id, Name = name };
            intent.Steps.Add(new EnemyIntentStepDefinition
            {
                Kind = EnemyIntentStepKind.SelfBuff,
                Amount = amount,
                BuffType = EnemyBuffType.AttackDamageBonus,
                DurationKind = EnemyDurationKind.Battle
            });
            return intent;
        }

        public static EnemyAiRuleDefinition Rule(
            string intentId,
            int priority = 0,
            double weight = 1,
            EnemyAiConditionType condition = EnemyAiConditionType.Always,
            double? conditionValue = null,
            double? minHpPct = null,
            double? maxHpPct = null,
            int cooldownRounds = 0,
            int? maxUsesPerBattle = null,
            bool enabled = true)
        {
            return new EnemyAiRuleDefinition
            {
                IntentId = intentId,
                Priority = priority,
                Weight = weight,
                Condition = condition,
                ConditionValue = conditionValue,
                MinHpPct = minHpPct,
                MaxHpPct = maxHpPct,
                CooldownRounds = cooldownRounds,
                MaxUsesPerBattle = maxUsesPerBattle,
                Enabled = enabled
            };
        }

        public static EnemyAiCatalog Catalog(
            EnemyDefinition enemy,
            IEnumerable<EnemyIntentDefinition> intents,
            IEnumerable<EnemyAttackTemplateDefinition> templates)
        {
            return new EnemyAiCatalog(
                new[] { enemy },
                intents ?? new EnemyIntentDefinition[0],
                templates ?? new EnemyAttackTemplateDefinition[0]);
        }

        public static EnemyDefinition Enemy(
            string id,
            int maxHp,
            int aggroDistance,
            int moveBudget,
            EnemyAiMode aiMode = EnemyAiMode.Priority,
            EnemyTargetingRule targetingRule = EnemyTargetingRule.NearestHostile,
            bool avoidImmediateRepeat = false)
        {
            return new EnemyDefinition
            {
                Id = id,
                Name = id,
                MaxHp = maxHp,
                Speed = 3,
                AggroDistance = aggroDistance,
                MoveBudget = moveBudget,
                AiMode = aiMode,
                AvoidImmediateRepeat = avoidImmediateRepeat,
                TargetingRule = targetingRule
            };
        }

        public static int Distance(TestWorld world, int cellA, int cellB)
        {
            return world.Map.GetCell(cellA).Coord.DistanceTo(world.Map.GetCell(cellB).Coord);
        }
    }
}
