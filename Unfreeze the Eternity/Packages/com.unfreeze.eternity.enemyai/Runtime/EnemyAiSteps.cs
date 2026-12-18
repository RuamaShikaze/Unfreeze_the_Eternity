using System;
using System.Collections.Generic;
using Unfreeze.Eternity.Battle;
using Unfreeze.Eternity.Map.Queries;
using Unfreeze.Eternity.Map.Regions;

namespace Unfreeze.Eternity.EnemyAI
{
    /// <summary>
    /// Executes an attack at a locked attack-center cell with a pre-rotated region. This is the
    /// enemyai alternative to the battle core's self-anchored EnemyAttackStep.
    /// </summary>
    public sealed class EnemyAiAttackStep : IEnemyIntentStep
    {
        private readonly EnemyAiRuntime _runtime;
        private readonly RegionDefinition _region;
        private readonly int _centerCellId;
        private readonly DamageType _damageType;
        private readonly int _rotationSteps;

        internal EnemyAiAttackStep(
            EnemyAiRuntime runtime,
            RegionDefinition region,
            int centerCellId,
            DamageType damageType,
            int rotationSteps)
        {
            _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
            _region = region ?? throw new ArgumentNullException(nameof(region));
            _centerCellId = centerCellId;
            _damageType = damageType;
            _rotationSteps = ((rotationSteps % 6) + 6) % 6;
        }

        /// <summary>Rotated attack region; its cells are relative to the attack center.</summary>
        public RegionDefinition Region
        {
            get { return _region; }
        }

        /// <summary>The locked attack-center cell id.</summary>
        public int CenterCellId
        {
            get { return _centerCellId; }
        }

        public DamageType DamageType
        {
            get { return _damageType; }
        }

        public int RotationSteps
        {
            get { return _rotationSteps; }
        }

        public void Execute(BattleEngine engine, BattleUnit enemy)
        {
            if (engine == null || enemy == null || engine.IsBattleEnded || !enemy.IsAlive)
            {
                return;
            }
            EngineRuntimeState state = _runtime.GetState(engine);
            UnitRuntimeState unitState = state.GetUnit(enemy.Id);
            RegionPlacementResult placement = RegionPlacementQuery.Resolve(
                engine.Map, _region, _centerCellId);
            long attackId = state.NextAttackId++;
            engine.Events.Record(
                BattleEventType.EnemyAttack,
                "Enemy " + enemy.Name + " attacks with region " + _region.Id +
                " at cell #" + _centerCellId,
                unitId: enemy.Id,
                cellId: _centerCellId,
                tag: _region.Id);

            int segmentIndex = 0;
            IReadOnlyList<RegionPlacement> cells = placement.EffectiveCells;
            for (int cellIndex = 0; cellIndex < cells.Count; cellIndex++)
            {
                if (engine.IsBattleEnded)
                {
                    return;
                }
                RegionPlacement placementCell = cells[cellIndex];
                RegionCellData data = placementCell.Data;
                if (data == null || data.ValueCount == 0)
                {
                    continue;
                }
                for (int valueIndex = 0; valueIndex < data.ValueCount; valueIndex++)
                {
                    if (engine.IsBattleEnded)
                    {
                        return;
                    }
                    double rawValue = data.Values[valueIndex];
                    int amount = rawValue <= 0 ? 0 : (int)Math.Floor(rawValue);
                    if (amount <= 0)
                    {
                        continue;
                    }
                    amount += unitState.AttackDamageBonus;
                    if (amount <= 0)
                    {
                        continue;
                    }
                    BattleUnit victim = engine.Board.GetUnitAt(placementCell.MapCellId);
                    if (victim == null || !victim.IsAlive)
                    {
                        continue;
                    }
                    if (engine.Rules.EnemyAttacksHitOpponentsOnly && victim.Team == enemy.Team)
                    {
                        continue;
                    }
                    var segment = new DamageSegment
                    {
                        Target = victim,
                        Source = enemy,
                        Amount = amount,
                        Type = _damageType,
                        Origin = DamageOrigin.EnemyAttack,
                        AttackId = attackId,
                        SegmentIndex = segmentIndex++,
                        CellId = placementCell.MapCellId,
                        Description = _region.Id
                    };
                    engine.Damage.Deal(segment);
                }
            }
        }
    }

    internal sealed class EnemyAiGainShieldStep : IEnemyIntentStep
    {
        private readonly EnemyAiRuntime _runtime;
        private readonly int _amount;
        private readonly EnemyDurationKind _durationKind;
        private readonly int _durationRounds;

        public EnemyAiGainShieldStep(
            EnemyAiRuntime runtime,
            double amount,
            EnemyDurationKind durationKind,
            int durationRounds)
        {
            _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
            _amount = amount <= 0 ? 0 : (int)Math.Floor(amount);
            _durationKind = durationKind;
            _durationRounds = durationRounds;
        }

        public void Execute(BattleEngine engine, BattleUnit enemy)
        {
            if (engine == null || enemy == null || engine.IsBattleEnded || !enemy.IsAlive || _amount <= 0)
            {
                return;
            }
            UnitRuntimeState unitState = _runtime.GetState(engine).GetUnit(enemy.Id);
            unitState.ShieldRefreshValue += _amount;
            enemy.Shield += _amount;
            engine.Events.Record(
                BattleEventType.ModuleEvent,
                "Enemy " + enemy.Name + " gained " + _amount + " shield",
                unitId: enemy.Id,
                amount: _amount,
                value: unitState.ShieldRefreshValue,
                tag: "enemy_shield");
            if (_durationKind != EnemyDurationKind.Battle &&
                _durationKind != EnemyDurationKind.Permanent)
            {
                engine.Events.Record(
                    BattleEventType.ModuleEvent,
                    "Enemy shield duration '" + _durationKind +
                    "' is not implemented; shield uses the default per-turn refresh",
                    unitId: enemy.Id,
                    amount: _durationRounds,
                    tag: "enemy_ai_warning");
            }
        }
    }

    internal sealed class EnemyAiSelfBuffStep : IEnemyIntentStep
    {
        private readonly EnemyAiRuntime _runtime;
        private readonly EnemyBuffType _buffType;
        private readonly int _amount;
        private readonly EnemyDurationKind _durationKind;
        private readonly int _durationRounds;

        public EnemyAiSelfBuffStep(
            EnemyAiRuntime runtime,
            EnemyBuffType buffType,
            double amount,
            EnemyDurationKind durationKind,
            int durationRounds)
        {
            _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
            _buffType = buffType;
            _amount = amount <= 0 ? 0 : (int)Math.Floor(amount);
            _durationKind = durationKind;
            _durationRounds = durationRounds;
        }

        public void Execute(BattleEngine engine, BattleUnit enemy)
        {
            if (engine == null || enemy == null || engine.IsBattleEnded || !enemy.IsAlive || _amount <= 0)
            {
                return;
            }
            if (_buffType == EnemyBuffType.AttackDamageBonus)
            {
                _runtime.GetState(engine).GetUnit(enemy.Id).AttackDamageBonus += _amount;
                engine.Events.Record(
                    BattleEventType.ModuleEvent,
                    "Enemy " + enemy.Name + " gained +" + _amount + " attack damage per segment",
                    unitId: enemy.Id,
                    amount: _amount,
                    tag: "enemy_attack_damage_bonus");
            }
            else
            {
                engine.Events.Record(
                    BattleEventType.ModuleEvent,
                    "Enemy self buff '" + _buffType + "' is not implemented",
                    unitId: enemy.Id,
                    tag: "enemy_ai_warning");
            }
            if (_durationKind != EnemyDurationKind.Battle &&
                _durationKind != EnemyDurationKind.Permanent)
            {
                engine.Events.Record(
                    BattleEventType.ModuleEvent,
                    "Enemy buff duration '" + _durationKind + "' is not implemented; buff remains for this battle",
                    unitId: enemy.Id,
                    amount: _durationRounds,
                    tag: "enemy_ai_warning");
            }
        }
    }
}
