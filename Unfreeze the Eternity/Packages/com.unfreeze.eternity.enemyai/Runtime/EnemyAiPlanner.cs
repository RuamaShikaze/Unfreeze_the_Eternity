using System;
using System.Collections.Generic;
using Unfreeze.Eternity.Battle;
using Unfreeze.Eternity.Map;
using Unfreeze.Eternity.Map.Queries;

namespace Unfreeze.Eternity.EnemyAI
{
    /// <summary>
    /// Data-driven enemy planner. It implements the battle core's IEnemyIntentPlanner:
    /// aggro check -> intent-rule selection -> positioning based on attack coverage ->
    /// move / move+attack / attack / self-action lock.
    /// </summary>
    public sealed class EnemyAiPlanner : IEnemyIntentPlanner
    {
        private const string TauntStatusId = "taunt";

        private readonly EnemyAiCatalog _catalog;
        private readonly EnemyAiRuntime _runtime = new EnemyAiRuntime();
        private readonly HashSet<BattleEngine> _shieldHooksRegistered = new HashSet<BattleEngine>();
        private readonly Dictionary<string, PreparedAttackTemplate> _preparedTemplates =
            new Dictionary<string, PreparedAttackTemplate>(StringComparer.Ordinal);

        public EnemyAiPlanner(EnemyAiCatalog catalog, IEnemyTauntRangeProvider tauntRangeProvider = null)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            TauntRangeProvider = tauntRangeProvider;
        }

        public EnemyAiCatalog Catalog
        {
            get { return _catalog; }
        }

        /// <summary>
        /// Optional bridge to card-defined taunt radii. When null, any unit carrying the
        /// "taunt" status is treated as a taunt source (integration fallback).
        /// </summary>
        public IEnemyTauntRangeProvider TauntRangeProvider { get; set; }

        /// <summary>
        /// Associates a spawned BattleUnit with a catalog enemy. BattleUnit currently has no
        /// definition id, so this mapping (or a unique name match) is how the planner knows
        /// which rules/intents belong to the unit.
        /// </summary>
        public void BindEnemy(BattleEngine engine, BattleUnit unit, string enemyId)
        {
            if (engine == null)
            {
                throw new ArgumentNullException(nameof(engine));
            }
            if (unit == null)
            {
                throw new ArgumentNullException(nameof(unit));
            }
            EnemyDefinition definition;
            if (!_catalog.TryGetEnemy(enemyId, out definition))
            {
                throw new ArgumentException("Unknown enemy id '" + enemyId + "'.", nameof(enemyId));
            }
            _runtime.GetState(engine).GetUnit(unit.Id).EnemyId = definition.Id;
        }

        public EnemyIntent PlanIntent(BattleEngine engine, BattleUnit enemy)
        {
            if (engine == null || enemy == null || !enemy.IsAlive || engine.IsBattleEnded)
            {
                return null;
            }
            EnsureShieldRefreshHook(engine);
            if (engine.Player == null || !engine.Player.IsAlive)
            {
                return null;
            }

            EngineRuntimeState engineState = _runtime.GetState(engine);
            UnitRuntimeState unitState = engineState.GetUnit(enemy.Id);
            EnemyDefinition definition = ResolveDefinition(enemy, unitState);
            if (definition == null)
            {
                return null;
            }

            // 主创确认：按与主角的六边形距离判定；范围外完全待机（连自身意图也不执行）。
            if (!IsPlayerInAggro(engine, enemy, definition))
            {
                return null;
            }

            BattleUnit target = SelectTarget(engine, enemy, definition.TargetingRule);
            if (target == null)
            {
                return null;
            }

            int ruleIndex;
            EnemyIntentDefinition intent;
            if (!TrySelectRule(engine, enemy, definition, target, unitState,
                    out ruleIndex, out intent))
            {
                return null;
            }

            EnemyIntent plan = BuildIntent(engine, enemy, definition, target, intent, unitState);
            if (plan == null || plan.IsEmpty)
            {
                return null;
            }

            RuleRuntimeState ruleState = unitState.GetRule(ruleIndex);
            ruleState.LastUsedTurn = engine.TurnNumber;
            ruleState.UseCount++;
            unitState.LastIntentId = intent.Id;
            unitState.LastRuleIndex = ruleIndex;
            return plan;
        }

        // ---------------------------------------------------------------------
        // Definition / targeting / aggro
        // ---------------------------------------------------------------------

        private EnemyDefinition ResolveDefinition(BattleUnit enemy, UnitRuntimeState unitState)
        {
            EnemyDefinition definition;
            if (!string.IsNullOrEmpty(unitState.EnemyId) &&
                _catalog.TryGetEnemy(unitState.EnemyId, out definition))
            {
                return definition;
            }
            if (_catalog.TryGetEnemyByName(enemy.Name, out definition))
            {
                unitState.EnemyId = definition.Id;
                return definition;
            }
            return null;
        }

        private static bool IsPlayerInAggro(BattleEngine engine, BattleUnit enemy, EnemyDefinition definition)
        {
            HexCell enemyCell;
            HexCell playerCell;
            if (!engine.Map.TryGetCell(enemy.CellId, out enemyCell) ||
                !engine.Map.TryGetCell(engine.Player.CellId, out playerCell))
            {
                return false;
            }
            if (enemyCell.Plane != playerCell.Plane)
            {
                return false;
            }
            return enemyCell.Coord.DistanceTo(playerCell.Coord) <= definition.AggroDistance;
        }

        private BattleUnit SelectTarget(BattleEngine engine, BattleUnit enemy, EnemyTargetingRule rule)
        {
            if (rule == EnemyTargetingRule.PlayerOnly)
            {
                BattleUnit player = engine.Player;
                return player != null && player.IsAlive && IsOnSamePlane(engine, enemy.CellId, player.CellId)
                    ? player
                    : null;
            }

            var candidates = new List<BattleUnit>();
            var taunting = new List<BattleUnit>();
            IReadOnlyList<BattleUnit> units = engine.Units;
            for (int i = 0; i < units.Count; i++)
            {
                BattleUnit unit = units[i];
                if (unit == null || !unit.IsAlive || unit.Team != Team.Player)
                {
                    continue;
                }
                if (!IsOnSamePlane(engine, enemy.CellId, unit.CellId))
                {
                    continue;
                }
                candidates.Add(unit);
                if (rule == EnemyTargetingRule.TauntFirstThenNearest &&
                    unit.HasStatus(TauntStatusId) &&
                    IsTauntEffective(engine, enemy, unit))
                {
                    taunting.Add(unit);
                }
            }
            if (candidates.Count == 0)
            {
                return null;
            }

            if (rule == EnemyTargetingRule.LowestHp)
            {
                BattleUnit best = null;
                for (int i = 0; i < candidates.Count; i++)
                {
                    BattleUnit candidate = candidates[i];
                    if (best == null || candidate.Hp < best.Hp ||
                        (candidate.Hp == best.Hp && candidate.Id < best.Id))
                    {
                        best = candidate;
                    }
                }
                return best;
            }

            if (rule == EnemyTargetingRule.TauntFirstThenNearest && taunting.Count > 0)
            {
                return SelectNearest(engine, enemy, taunting);
            }
            return SelectNearest(engine, enemy, candidates);
        }

        private static BattleUnit SelectNearest(BattleEngine engine, BattleUnit enemy, List<BattleUnit> candidates)
        {
            HexCell enemyCell = engine.Map.GetCell(enemy.CellId);
            BattleUnit best = null;
            int bestDistance = int.MaxValue;
            for (int i = 0; i < candidates.Count; i++)
            {
                BattleUnit candidate = candidates[i];
                int distance = enemyCell.Coord.DistanceTo(engine.Map.GetCell(candidate.CellId).Coord);
                if (best == null || distance < bestDistance ||
                    (distance == bestDistance && candidate.Id < best.Id))
                {
                    best = candidate;
                    bestDistance = distance;
                }
            }
            return best;
        }

        private static bool IsOnSamePlane(BattleEngine engine, int cellAId, int cellBId)
        {
            HexCell a;
            HexCell b;
            return engine.Map.TryGetCell(cellAId, out a) &&
                   engine.Map.TryGetCell(cellBId, out b) &&
                   a.Plane == b.Plane;
        }

        private bool IsTauntEffective(BattleEngine engine, BattleUnit enemy, BattleUnit taunter)
        {
            IEnemyTauntRangeProvider provider = TauntRangeProvider;
            if (provider == null)
            {
                return true;
            }
            int radiusHex;
            if (!provider.TryGetTauntRadius(taunter, out radiusHex) || radiusHex < 0)
            {
                return false;
            }
            HexCell enemyCell = engine.Map.GetCell(enemy.CellId);
            HexCell taunterCell = engine.Map.GetCell(taunter.CellId);
            if (enemyCell.Plane != taunterCell.Plane)
            {
                return false;
            }
            return enemyCell.Coord.DistanceTo(taunterCell.Coord) <= radiusHex;
        }

        private void EnsureShieldRefreshHook(BattleEngine engine)
        {
            if (!_shieldHooksRegistered.Add(engine))
            {
                return;
            }
            engine.Triggers.Add(
                TriggerType.TurnStarted,
                TriggerLifetime.Battle,
                delegate(BattleTriggerContext context)
                {
                    if (context != null && context.Engine != null)
                    {
                        RefreshEnemyShields(context.Engine);
                    }
                });
        }

        private void RefreshEnemyShields(BattleEngine engine)
        {
            EngineRuntimeState state = _runtime.GetState(engine);
            IReadOnlyList<BattleUnit> enemies = engine.GetAliveEnemies();
            for (int i = 0; i < enemies.Count; i++)
            {
                BattleUnit enemy = enemies[i];
                UnitRuntimeState unitState = state.GetUnit(enemy.Id);
                EnemyDefinition definition = ResolveDefinition(enemy, unitState);
                if (definition == null)
                {
                    continue;
                }
                int targetShield = unitState.ShieldRefreshValue;
                if (enemy.Shield == targetShield)
                {
                    continue;
                }
                int previousShield = enemy.Shield;
                enemy.Shield = targetShield;
                engine.Events.Record(
                    BattleEventType.ModuleEvent,
                    "Enemy " + enemy.Name + " shield refreshed from " + previousShield +
                    " to " + targetShield,
                    unitId: enemy.Id,
                    amount: targetShield,
                    tag: "enemy_shield_refreshed");
            }
        }

        // ---------------------------------------------------------------------
        // Rule selection
        // ---------------------------------------------------------------------

        private sealed class RuleCandidate
        {
            public int RuleIndex;
            public EnemyAiRuleDefinition Rule;
            public EnemyIntentDefinition Intent;
        }

        private bool TrySelectRule(
            BattleEngine engine,
            BattleUnit enemy,
            EnemyDefinition definition,
            BattleUnit target,
            UnitRuntimeState unitState,
            out int ruleIndex,
            out EnemyIntentDefinition intent)
        {
            ruleIndex = -1;
            intent = null;
            var candidates = new List<RuleCandidate>();
            var coverageCache = new Dictionary<string, bool>(StringComparer.Ordinal);
            for (int i = 0; i < definition.Rules.Count; i++)
            {
                EnemyAiRuleDefinition rule = definition.Rules[i];
                if (rule == null || !rule.Enabled || !PhaseAllows(rule, enemy))
                {
                    continue;
                }
                RuleRuntimeState ruleState = unitState.GetRule(i);
                if (!CooldownAllows(rule, ruleState, engine.TurnNumber))
                {
                    continue;
                }
                if (rule.MaxUsesPerBattle.HasValue && ruleState.UseCount >= rule.MaxUsesPerBattle.Value)
                {
                    continue;
                }
                EnemyIntentDefinition candidateIntent;
                if (!_catalog.TryGetIntent(rule.IntentId, out candidateIntent))
                {
                    continue;
                }
                if (!ConditionSatisfied(engine, enemy, enemy.CellId, target, rule, candidateIntent, coverageCache))
                {
                    continue;
                }
                candidates.Add(new RuleCandidate
                {
                    RuleIndex = i,
                    Rule = rule,
                    Intent = candidateIntent
                });
            }
            if (candidates.Count == 0)
            {
                return false;
            }

            if (definition.AvoidImmediateRepeat && !string.IsNullOrEmpty(unitState.LastIntentId))
            {
                var filtered = new List<RuleCandidate>();
                for (int i = 0; i < candidates.Count; i++)
                {
                    if (!string.Equals(candidates[i].Intent.Id, unitState.LastIntentId, StringComparison.Ordinal))
                    {
                        filtered.Add(candidates[i]);
                    }
                }
                if (filtered.Count > 0)
                {
                    candidates = filtered;
                }
            }

            RuleCandidate chosen = ChooseCandidate(engine, definition, unitState, candidates);
            if (chosen == null)
            {
                return false;
            }
            ruleIndex = chosen.RuleIndex;
            intent = chosen.Intent;
            return true;
        }

        private static bool PhaseAllows(EnemyAiRuleDefinition rule, BattleUnit enemy)
        {
            double hpPct = enemy.MaxHp <= 0 ? 0 : (enemy.Hp * 100.0) / enemy.MaxHp;
            if (rule.MinHpPct.HasValue && hpPct < rule.MinHpPct.Value)
            {
                return false;
            }
            if (rule.MaxHpPct.HasValue && hpPct > rule.MaxHpPct.Value)
            {
                return false;
            }
            return true;
        }

        private static bool CooldownAllows(EnemyAiRuleDefinition rule, RuleRuntimeState state, int currentTurn)
        {
            if (rule.CooldownRounds <= 0 || state.LastUsedTurn == int.MinValue)
            {
                return true;
            }
            return currentTurn - state.LastUsedTurn > rule.CooldownRounds;
        }

        private bool ConditionSatisfied(
            BattleEngine engine,
            BattleUnit enemy,
            int fromCellId,
            BattleUnit target,
            EnemyAiRuleDefinition rule,
            EnemyIntentDefinition intent,
            Dictionary<string, bool> coverageCache)
        {
            switch (rule.Condition)
            {
                case EnemyAiConditionType.Always:
                    return true;
                case EnemyAiConditionType.TargetInAttackRegion:
                    return HasAttackStep(intent) &&
                           GetIntentCoverage(engine, fromCellId, target, intent, coverageCache);
                case EnemyAiConditionType.TargetOutsideAttackRegion:
                    return HasAttackStep(intent) &&
                           !GetIntentCoverage(engine, fromCellId, target, intent, coverageCache);
                case EnemyAiConditionType.SelfShieldAtMost:
                    return rule.ConditionValue.HasValue && enemy.Shield <= rule.ConditionValue.Value;
                case EnemyAiConditionType.SelfShieldAtLeast:
                    return rule.ConditionValue.HasValue && enemy.Shield >= rule.ConditionValue.Value;
                case EnemyAiConditionType.TargetHasStatus:
                    return !string.IsNullOrEmpty(rule.ConditionStatusId) &&
                           target.HasStatus(rule.ConditionStatusId);
                case EnemyAiConditionType.RoundAtLeast:
                    return rule.ConditionRound.HasValue && engine.TurnNumber >= rule.ConditionRound.Value;
                default:
                    return false;
            }
        }

        private bool GetIntentCoverage(
            BattleEngine engine,
            int fromCellId,
            BattleUnit target,
            EnemyIntentDefinition intent,
            Dictionary<string, bool> coverageCache)
        {
            bool value;
            if (coverageCache.TryGetValue(intent.Id, out value))
            {
                return value;
            }
            value = CanIntentCover(engine, fromCellId, target, intent);
            coverageCache.Add(intent.Id, value);
            return value;
        }

        private RuleCandidate ChooseCandidate(
            BattleEngine engine,
            EnemyDefinition definition,
            UnitRuntimeState unitState,
            List<RuleCandidate> candidates)
        {
            if (definition.AiMode == EnemyAiMode.Priority)
            {
                RuleCandidate best = null;
                for (int i = 0; i < candidates.Count; i++)
                {
                    RuleCandidate candidate = candidates[i];
                    if (best == null || candidate.Rule.Priority > best.Rule.Priority ||
                        (candidate.Rule.Priority == best.Rule.Priority &&
                         candidate.RuleIndex < best.RuleIndex))
                    {
                        best = candidate;
                    }
                }
                return best;
            }

            if (definition.AiMode == EnemyAiMode.Sequence)
            {
                var order = new List<int>();
                for (int i = 0; i < definition.Rules.Count; i++)
                {
                    order.Add(i);
                }
                order.Sort(delegate(int a, int b)
                {
                    EnemyAiRuleDefinition ruleA = definition.Rules[a];
                    EnemyAiRuleDefinition ruleB = definition.Rules[b];
                    int priorityCompare = ruleB == null || ruleA == null
                        ? 0
                        : ruleB.Priority.CompareTo(ruleA.Priority);
                    return priorityCompare != 0 ? priorityCompare : a.CompareTo(b);
                });
                var byIndex = new Dictionary<int, RuleCandidate>();
                for (int i = 0; i < candidates.Count; i++)
                {
                    byIndex[candidates[i].RuleIndex] = candidates[i];
                }
                int start = 0;
                if (unitState.LastRuleIndex >= 0)
                {
                    int lastPosition = order.IndexOf(unitState.LastRuleIndex);
                    if (lastPosition >= 0)
                    {
                        start = (lastPosition + 1) % order.Count;
                    }
                }
                for (int offset = 0; offset < order.Count; offset++)
                {
                    int index = order[(start + offset) % order.Count];
                    RuleCandidate candidate;
                    if (byIndex.TryGetValue(index, out candidate))
                    {
                        return candidate;
                    }
                }
                return candidates[0];
            }

            double totalWeight = 0;
            for (int i = 0; i < candidates.Count; i++)
            {
                if (candidates[i].Rule.Weight > 0)
                {
                    totalWeight += candidates[i].Rule.Weight;
                }
            }
            if (totalWeight <= 0)
            {
                return candidates[0];
            }
            double roll = (engine.Random.NextInt(1000000) / 1000000.0) * totalWeight;
            double cumulative = 0;
            for (int i = 0; i < candidates.Count; i++)
            {
                double weight = candidates[i].Rule.Weight;
                if (weight <= 0)
                {
                    continue;
                }
                cumulative += weight;
                if (roll < cumulative)
                {
                    return candidates[i];
                }
            }
            return candidates[candidates.Count - 1];
        }

        // ---------------------------------------------------------------------
        // Attack coverage / intent building
        // ---------------------------------------------------------------------

        private static bool HasAttackStep(EnemyIntentDefinition intent)
        {
            for (int i = 0; i < intent.Steps.Count; i++)
            {
                if (intent.Steps[i] != null &&
                    intent.Steps[i].Kind == EnemyIntentStepKind.Attack)
                {
                    return true;
                }
            }
            return false;
        }

        private bool CanIntentCover(BattleEngine engine, int fromCellId, BattleUnit target, EnemyIntentDefinition intent)
        {
            bool hasAttack = false;
            for (int i = 0; i < intent.Steps.Count; i++)
            {
                EnemyIntentStepDefinition step = intent.Steps[i];
                if (step == null || step.Kind != EnemyIntentStepKind.Attack)
                {
                    continue;
                }
                hasAttack = true;
                PreparedAttackTemplate template = GetPreparedTemplate(step.AttackTemplateId);
                if (template == null)
                {
                    return false;
                }
                if (EnemyAiAttackPlacement.FindBest(
                        engine, target, fromCellId, template, step.DamageType, 0, false) == null)
                {
                    return false;
                }
            }
            return hasAttack;
        }

        private bool CanIntentCenter(BattleEngine engine, int fromCellId, BattleUnit target, EnemyIntentDefinition intent)
        {
            bool hasAttack = false;
            for (int i = 0; i < intent.Steps.Count; i++)
            {
                EnemyIntentStepDefinition step = intent.Steps[i];
                if (step == null || step.Kind != EnemyIntentStepKind.Attack)
                {
                    continue;
                }
                hasAttack = true;
                PreparedAttackTemplate template = GetPreparedTemplate(step.AttackTemplateId);
                if (template == null)
                {
                    return false;
                }
                if (EnemyAiAttackPlacement.FindBest(
                        engine, target, fromCellId, template, step.DamageType, 0, true) == null)
                {
                    return false;
                }
            }
            return hasAttack;
        }

        private PreparedAttackTemplate GetPreparedTemplate(string templateId)
        {
            PreparedAttackTemplate prepared;
            if (_preparedTemplates.TryGetValue(templateId ?? string.Empty, out prepared))
            {
                return prepared;
            }
            EnemyAttackTemplateDefinition definition;
            if (!_catalog.TryGetTemplate(templateId, out definition))
            {
                return null;
            }
            prepared = new PreparedAttackTemplate(definition);
            _preparedTemplates.Add(templateId, prepared);
            return prepared;
        }

        private EnemyIntent BuildIntent(
            BattleEngine engine,
            BattleUnit enemy,
            EnemyDefinition definition,
            BattleUnit target,
            EnemyIntentDefinition intent,
            UnitRuntimeState unitState)
        {
            bool attackIntent = HasAttackStep(intent);
            if (!attackIntent)
            {
                return BuildSelfOnlyIntent(engine, enemy, unitState, intent);
            }

            int currentCellId = enemy.CellId;
            bool coverNow = CanIntentCover(engine, currentCellId, target, intent);
            bool centerNow = CanIntentCenter(engine, currentCellId, target, intent);

            if (coverNow)
            {
                if (centerNow)
                {
                    return BuildAttackIntent(engine, enemy, unitState, intent, target, true, 0);
                }
                int centerCost;
                int centerCellId = FindReachableCenterCell(
                    engine, enemy, intent, target, definition.MoveBudget, out centerCost);
                if (centerCellId != 0 && centerCost < definition.MoveBudget)
                {
                    return BuildAttackIntent(engine, enemy, unitState, intent, target, true, centerCellId);
                }
                return BuildAttackIntent(engine, enemy, unitState, intent, target, false, 0);
            }

            int centerReachableCost;
            int centerReachableCellId = FindReachableCenterCell(
                engine, enemy, intent, target, definition.MoveBudget, out centerReachableCost);
            if (centerReachableCellId != 0)
            {
                if (centerReachableCost < definition.MoveBudget)
                {
                    // 主创补充：能剩下 move_budget 时，移动后执行这一次攻击。
                    return BuildAttackIntent(
                        engine, enemy, unitState, intent, target, true, centerReachableCellId);
                }
                // 预算刚好耗尽：只移动，不攻击。
                return new EnemyIntent("移动", new EnemyMoveStep(centerReachableCellId));
            }

            int approachCellId = FindApproachCell(engine, enemy, intent, target, definition.MoveBudget);
            if (approachCellId == 0 || approachCellId == currentCellId)
            {
                return null;
            }
            return new EnemyIntent("移动", new EnemyMoveStep(approachCellId));
        }

        private EnemyIntent BuildSelfOnlyIntent(
            BattleEngine engine,
            BattleUnit enemy,
            UnitRuntimeState unitState,
            EnemyIntentDefinition intent)
        {
            var steps = new List<IEnemyIntentStep>();
            AddNonAttackSteps(engine, enemy, unitState, intent, steps);
            if (steps.Count == 0)
            {
                return null;
            }
            return new EnemyIntent(intent.Name, steps);
        }

        private EnemyIntent BuildAttackIntent(
            BattleEngine engine,
            BattleUnit enemy,
            UnitRuntimeState unitState,
            EnemyIntentDefinition intent,
            BattleUnit target,
            bool centerOnTarget,
            int moveCellId)
        {
            var steps = new List<IEnemyIntentStep>();
            int finalCellId = enemy.CellId;
            if (moveCellId != 0 && moveCellId != enemy.CellId)
            {
                steps.Add(new EnemyMoveStep(moveCellId));
                finalCellId = moveCellId;
            }

            for (int i = 0; i < intent.Steps.Count; i++)
            {
                EnemyIntentStepDefinition step = intent.Steps[i];
                if (step == null)
                {
                    continue;
                }
                if (step.Kind != EnemyIntentStepKind.Attack)
                {
                    AddNonAttackStep(engine, enemy, unitState, step, steps);
                    continue;
                }

                PreparedAttackTemplate template = GetPreparedTemplate(step.AttackTemplateId);
                if (template == null)
                {
                    return null;
                }

                EnemyAttackPlacement placement = null;
                if (centerOnTarget)
                {
                    placement = EnemyAiAttackPlacement.FindBest(
                        engine, target, finalCellId, template, step.DamageType,
                        unitState.AttackDamageBonus, true);
                }
                if (placement == null)
                {
                    placement = EnemyAiAttackPlacement.FindBest(
                        engine, target, finalCellId, template, step.DamageType,
                        unitState.AttackDamageBonus, false);
                }
                if (placement == null)
                {
                    // Keep the locked intent structurally valid even if a multi-attack-step
                    // intent has a step that cannot reach this target from the final cell.
                    placement = new EnemyAttackPlacement
                    {
                        Rotation = template.Rotations[0],
                        CenterCellId = finalCellId,
                        CenterDistanceToTarget = 0,
                        DamageScore = 0
                    };
                }
                steps.Add(new EnemyAiAttackStep(
                    _runtime,
                    placement.Rotation.Region,
                    placement.CenterCellId,
                    step.DamageType,
                    placement.Rotation.Rotation));
            }

            if (steps.Count == 0)
            {
                return null;
            }
            string name = moveCellId != 0 && moveCellId != enemy.CellId
                ? "移动＋" + intent.Name
                : intent.Name;
            return new EnemyIntent(name, steps);
        }

        private void AddNonAttackSteps(
            BattleEngine engine,
            BattleUnit enemy,
            UnitRuntimeState unitState,
            EnemyIntentDefinition intent,
            List<IEnemyIntentStep> steps)
        {
            for (int i = 0; i < intent.Steps.Count; i++)
            {
                EnemyIntentStepDefinition step = intent.Steps[i];
                if (step != null && step.Kind != EnemyIntentStepKind.Attack)
                {
                    AddNonAttackStep(engine, enemy, unitState, step, steps);
                }
            }
        }

        private void AddNonAttackStep(
            BattleEngine engine,
            BattleUnit enemy,
            UnitRuntimeState unitState,
            EnemyIntentStepDefinition step,
            List<IEnemyIntentStep> steps)
        {
            if (step.Kind == EnemyIntentStepKind.GainShield)
            {
                steps.Add(new EnemyAiGainShieldStep(
                    _runtime, step.Amount, step.DurationKind, step.DurationRounds));
            }
            else if (step.Kind == EnemyIntentStepKind.SelfBuff)
            {
                steps.Add(new EnemyAiSelfBuffStep(
                    _runtime, step.BuffType, step.Amount, step.DurationKind, step.DurationRounds));
            }
        }

        private int FindReachableCenterCell(
            BattleEngine engine,
            BattleUnit enemy,
            EnemyIntentDefinition intent,
            BattleUnit target,
            int moveBudget,
            out int cost)
        {
            cost = int.MaxValue;
            if (moveBudget < 0)
            {
                return 0;
            }
            var traversalRules = new BattleTraversalRules(engine.Board, enemy, MovementTraits.None);
            ReachableResult reachable = ReachabilityQuery.GetReachable(
                engine.Map, enemy.CellId, moveBudget, traversalRules);
            IReadOnlyList<int> cellIds = reachable.CellIds;
            for (int i = 0; i < cellIds.Count; i++)
            {
                int cellId = cellIds[i];
                if (!CanIntentCenter(engine, cellId, target, intent))
                {
                    continue;
                }
                int cellCost;
                if (reachable.TryGetCost(cellId, out cellCost))
                {
                    cost = cellCost;
                    return cellId;
                }
            }
            return 0;
        }

        private int FindApproachCell(
            BattleEngine engine,
            BattleUnit enemy,
            EnemyIntentDefinition intent,
            BattleUnit target,
            int moveBudget)
        {
            if (moveBudget < 0)
            {
                return 0;
            }
            var traversalRules = new BattleTraversalRules(engine.Board, enemy, MovementTraits.None);
            ReachableResult reachable = ReachabilityQuery.GetReachable(
                engine.Map, enemy.CellId, moveBudget, traversalRules);
            HexCell targetCell = engine.Map.GetCell(target.CellId);
            int bestCell = 0;
            int bestDistance = int.MaxValue;
            int bestCost = int.MaxValue;
            bool bestCover = false;
            IReadOnlyList<int> cellIds = reachable.CellIds;
            for (int i = 0; i < cellIds.Count; i++)
            {
                int cellId = cellIds[i];
                HexCell cell = engine.Map.GetCell(cellId);
                int distance = cell.Coord.DistanceTo(targetCell.Coord);
                if (distance > bestDistance)
                {
                    continue;
                }
                int cellCost;
                reachable.TryGetCost(cellId, out cellCost);
                bool cover = CanIntentCover(engine, cellId, target, intent);
                bool better = bestCell == 0 ||
                              distance < bestDistance ||
                              (distance == bestDistance && cover && !bestCover) ||
                              (distance == bestDistance && cover == bestCover && cellCost < bestCost) ||
                              (distance == bestDistance && cover == bestCover &&
                               cellCost == bestCost && cellId < bestCell);
                if (better)
                {
                    bestCell = cellId;
                    bestDistance = distance;
                    bestCost = cellCost;
                    bestCover = cover;
                }
            }
            return bestCell;
        }
    }
}
