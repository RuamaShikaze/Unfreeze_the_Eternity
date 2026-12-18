using System;
using System.Collections.Generic;
using Unfreeze.Eternity.Battle;
using Unfreeze.Eternity.Map;
using Unfreeze.Eternity.Map.Regions;

namespace Unfreeze.Eternity.EnemyAI
{
    public enum EnemyAiMode
    {
        WeightedRandom = 0,
        Priority = 1,
        Sequence = 2
    }

    public enum EnemyAiConditionType
    {
        Always = 0,
        TargetInAttackRegion = 1,
        TargetOutsideAttackRegion = 2,
        SelfShieldAtMost = 3,
        SelfShieldAtLeast = 4,
        TargetHasStatus = 5,
        RoundAtLeast = 6
    }

    public enum EnemyTargetingRule
    {
        NearestHostile = 0,
        TauntFirstThenNearest = 1,
        LowestHp = 2,
        PlayerOnly = 3
    }

    public enum EnemyIntentStepKind
    {
        Attack = 0,
        GainShield = 1,
        SelfBuff = 2
    }

    public enum EnemyBuffType
    {
        AttackDamageBonus = 0,
        SpeedBonus = 1
    }

    public enum EnemyDurationKind
    {
        Instant = 0,
        Turn = 1,
        Rounds = 2,
        Battle = 3,
        Permanent = 4
    }

    /// <summary>
    /// Optional bridge to the card/status layer: the taunt radius is authored in card data
    /// (for example status_definitions.taunt.rules_json.radius_hex). The host can implement this
    /// interface and pass it to EnemyAiPlanner; without it, any unit carrying the taunt status is
    /// treated as a taunt source.
    /// </summary>
    public interface IEnemyTauntRangeProvider
    {
        bool TryGetTauntRadius(BattleUnit taunter, out int radiusHex);
    }

    public sealed class EnemyAttackCellDefinition
    {
        public EnemyAttackCellDefinition()
        {
            Coord = HexCoord.Origin;
            Values = new double[0];
        }

        public EnemyAttackCellDefinition(HexCoord coord, double[] values)
        {
            Coord = coord;
            Values = values ?? new double[0];
        }

        public HexCoord Coord { get; set; }

        public double[] Values { get; set; }
    }

    public sealed class EnemyAttackTemplateDefinition
    {
        public EnemyAttackTemplateDefinition()
        {
            Id = string.Empty;
            Name = string.Empty;
            AttackCenter = HexCoord.Origin;
            Anchor = RegionAnchors.Target;
            ObstacleFilter = RegionObstacleFilter.AttackRange;
            Cells = new List<EnemyAttackCellDefinition>();
        }

        public string Id { get; set; }

        public string Name { get; set; }

        /// <summary>Maximum hex distance from the attacker to the chosen attack center.</summary>
        public int Range { get; set; }

        /// <summary>Cell inside the template that is normalized to (0,0) and used as the pivot.</summary>
        public HexCoord AttackCenter { get; set; }

        public string Anchor { get; set; }

        public RegionObstacleFilter ObstacleFilter { get; set; }

        public List<EnemyAttackCellDefinition> Cells { get; set; }
    }

    public sealed class EnemyAiRuleDefinition
    {
        public EnemyAiRuleDefinition()
        {
            IntentId = string.Empty;
            Weight = 1;
            Condition = EnemyAiConditionType.Always;
            Enabled = true;
        }

        public string IntentId { get; set; }

        public int Priority { get; set; }

        public double Weight { get; set; }

        public EnemyAiConditionType Condition { get; set; }

        public double? ConditionValue { get; set; }

        public string ConditionStatusId { get; set; }

        public int? ConditionRound { get; set; }

        public double? MinHpPct { get; set; }

        public double? MaxHpPct { get; set; }

        public int CooldownRounds { get; set; }

        public int? MaxUsesPerBattle { get; set; }

        public bool Enabled { get; set; }
    }

    public sealed class EnemyIntentStepDefinition
    {
        public EnemyIntentStepDefinition()
        {
            Kind = EnemyIntentStepKind.Attack;
            AttackTemplateId = string.Empty;
            DamageType = DamageType.Normal;
            BuffType = EnemyBuffType.AttackDamageBonus;
            DurationKind = EnemyDurationKind.Battle;
        }

        public EnemyIntentStepKind Kind { get; set; }

        public string AttackTemplateId { get; set; }

        public DamageType DamageType { get; set; }

        /// <summary>Shield amount or self-buff amount (numeric literal parsed from the database).</summary>
        public double Amount { get; set; }

        public EnemyBuffType BuffType { get; set; }

        public EnemyDurationKind DurationKind { get; set; }

        public int DurationRounds { get; set; }
    }

    public sealed class EnemyIntentDefinition
    {
        public EnemyIntentDefinition()
        {
            Id = string.Empty;
            Name = string.Empty;
            Steps = new List<EnemyIntentStepDefinition>();
        }

        public string Id { get; set; }

        public string Name { get; set; }

        public List<EnemyIntentStepDefinition> Steps { get; set; }
    }

    public sealed class EnemyDefinition
    {
        public EnemyDefinition()
        {
            Id = string.Empty;
            Name = string.Empty;
            MovementTraits = MovementTraits.None;
            AiMode = EnemyAiMode.WeightedRandom;
            TargetingRule = EnemyTargetingRule.NearestHostile;
            Rules = new List<EnemyAiRuleDefinition>();
        }

        public string Id { get; set; }

        public string Name { get; set; }

        public int MaxHp { get; set; }

        public int Speed { get; set; }

        public int AggroDistance { get; set; }

        public int MoveBudget { get; set; }

        public MovementTraits MovementTraits { get; set; }

        public EnemyAiMode AiMode { get; set; }

        public bool AvoidImmediateRepeat { get; set; }

        public EnemyTargetingRule TargetingRule { get; set; }

        public List<EnemyAiRuleDefinition> Rules { get; set; }
    }

    public sealed class EnemyAiCatalog
    {
        private readonly Dictionary<string, EnemyDefinition> _enemies =
            new Dictionary<string, EnemyDefinition>(StringComparer.Ordinal);
        private readonly Dictionary<string, EnemyDefinition> _enemiesByName =
            new Dictionary<string, EnemyDefinition>(StringComparer.Ordinal);
        private readonly Dictionary<string, EnemyIntentDefinition> _intents =
            new Dictionary<string, EnemyIntentDefinition>(StringComparer.Ordinal);
        private readonly Dictionary<string, EnemyAttackTemplateDefinition> _templates =
            new Dictionary<string, EnemyAttackTemplateDefinition>(StringComparer.Ordinal);

        public EnemyAiCatalog(
            IEnumerable<EnemyDefinition> enemies,
            IEnumerable<EnemyIntentDefinition> intents,
            IEnumerable<EnemyAttackTemplateDefinition> templates)
        {
            if (enemies == null)
            {
                throw new ArgumentNullException(nameof(enemies));
            }
            if (intents == null)
            {
                throw new ArgumentNullException(nameof(intents));
            }
            if (templates == null)
            {
                throw new ArgumentNullException(nameof(templates));
            }

            foreach (EnemyDefinition enemy in enemies)
            {
                if (enemy == null || string.IsNullOrWhiteSpace(enemy.Id))
                {
                    throw new ArgumentException("Enemy definitions must have a non-empty Id.", nameof(enemies));
                }
                if (_enemies.ContainsKey(enemy.Id))
                {
                    throw new ArgumentException("Duplicate enemy id '" + enemy.Id + "'.", nameof(enemies));
                }
                _enemies.Add(enemy.Id, enemy);
                if (!string.IsNullOrWhiteSpace(enemy.Name))
                {
                    if (_enemiesByName.ContainsKey(enemy.Name))
                    {
                        throw new ArgumentException("Duplicate enemy name '" + enemy.Name + "'.", nameof(enemies));
                    }
                    _enemiesByName.Add(enemy.Name, enemy);
                }
            }

            foreach (EnemyIntentDefinition intent in intents)
            {
                if (intent == null || string.IsNullOrWhiteSpace(intent.Id))
                {
                    throw new ArgumentException("Intent definitions must have a non-empty Id.", nameof(intents));
                }
                if (_intents.ContainsKey(intent.Id))
                {
                    throw new ArgumentException("Duplicate intent id '" + intent.Id + "'.", nameof(intents));
                }
                _intents.Add(intent.Id, intent);
            }

            foreach (EnemyAttackTemplateDefinition template in templates)
            {
                if (template == null || string.IsNullOrWhiteSpace(template.Id))
                {
                    throw new ArgumentException("Attack templates must have a non-empty Id.", nameof(templates));
                }
                if (_templates.ContainsKey(template.Id))
                {
                    throw new ArgumentException("Duplicate attack template id '" + template.Id + "'.", nameof(templates));
                }
                _templates.Add(template.Id, template);
            }
        }

        public bool TryGetEnemy(string enemyId, out EnemyDefinition enemy)
        {
            return _enemies.TryGetValue(enemyId ?? string.Empty, out enemy);
        }

        public bool TryGetEnemyByName(string name, out EnemyDefinition enemy)
        {
            return _enemiesByName.TryGetValue(name ?? string.Empty, out enemy);
        }

        public EnemyDefinition GetEnemy(string enemyId)
        {
            EnemyDefinition enemy;
            if (!_enemies.TryGetValue(enemyId ?? string.Empty, out enemy))
            {
                throw new KeyNotFoundException("Unknown enemy id '" + enemyId + "'.");
            }
            return enemy;
        }

        public bool TryGetIntent(string intentId, out EnemyIntentDefinition intent)
        {
            return _intents.TryGetValue(intentId ?? string.Empty, out intent);
        }

        public EnemyIntentDefinition GetIntent(string intentId)
        {
            EnemyIntentDefinition intent;
            if (!_intents.TryGetValue(intentId ?? string.Empty, out intent))
            {
                throw new KeyNotFoundException("Unknown intent id '" + intentId + "'.");
            }
            return intent;
        }

        public bool TryGetTemplate(string templateId, out EnemyAttackTemplateDefinition template)
        {
            return _templates.TryGetValue(templateId ?? string.Empty, out template);
        }

        public EnemyAttackTemplateDefinition GetTemplate(string templateId)
        {
            EnemyAttackTemplateDefinition template;
            if (!_templates.TryGetValue(templateId ?? string.Empty, out template))
            {
                throw new KeyNotFoundException("Unknown attack template id '" + templateId + "'.");
            }
            return template;
        }

        public IEnumerable<EnemyDefinition> Enemies
        {
            get { return _enemies.Values; }
        }
    }
}
