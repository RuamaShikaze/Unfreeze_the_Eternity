using System;
using System.Collections.Generic;

namespace Unfreeze.Eternity.Battle
{
    /// <summary>
    /// One damage instance ("一段"). A card damage entry, each chronological value of an enemy
    /// attack cell, and each triggered extra hit are separate segments.
    /// </summary>
    public sealed class DamageSegment
    {
        public BattleUnit Target { get; set; }

        public BattleUnit Source { get; set; }

        public int Amount { get; set; }

        public DamageType Type { get; set; }

        public DamageOrigin Origin { get; set; } = DamageOrigin.Other;

        /// <summary>Identifier shared by all segments of one enemy attack execution.</summary>
        public long AttackId { get; set; }

        /// <summary>Order of this value within the enemy attack; used for same-segment identity.</summary>
        public int SegmentIndex { get; set; }

        public int CellId { get; set; }

        /// <summary>Global unique id, assigned by the damage resolver if left at 0.</summary>
        public long SegmentId { get; set; }

        public string Description { get; set; }
    }

    public sealed class DamageResult
    {
        public BattleUnit Target { get; internal set; }
        public BattleUnit Source { get; internal set; }
        public DamageType Type { get; internal set; }
        public DamageOrigin Origin { get; internal set; }
        public int BaseAmount { get; internal set; }
        public int ShieldBefore { get; internal set; }
        public int ShieldAfter { get; internal set; }
        public int HpBefore { get; internal set; }
        public int HpAfter { get; internal set; }
        public int ShieldDamage { get; internal set; }
        public int BodyDamage { get; internal set; }
        public bool Intercepted { get; internal set; }
        public long SegmentId { get; internal set; }
        public long AttackId { get; internal set; }
        public int SegmentIndex { get; internal set; }
    }

    public sealed class DamageInterceptionRequest
    {
        public DamageInterceptionRequest(BattleEngine engine, DamageSegment segment)
        {
            Engine = engine ?? throw new ArgumentNullException(nameof(engine));
            Segment = segment ?? throw new ArgumentNullException(nameof(segment));
        }

        public BattleEngine Engine { get; }

        public DamageSegment Segment { get; }
    }

    /// <summary>
    /// Character module hook: return true to cancel a damage segment before it is applied to the
    /// player. The module may resolve other effects (prepared cards, movement) while doing so.
    /// </summary>
    public interface IDamageInterceptionModule
    {
        bool TryIntercept(DamageInterceptionRequest request);
    }

    /// <summary>
    /// Pure damage / shield settlement, separate from turn scheduling and card timing.
    /// Normal damage is x1 to body and x0.5 to shield; EMP is x0.5 to body and x1 to shield.
    /// Each segment scales and floors independently.
    /// </summary>
    public sealed class DamageResolver
    {
        private readonly BattleEngine _engine;

        internal DamageResolver(BattleEngine engine)
        {
            _engine = engine;
        }

        public DamageResult Deal(DamageSegment segment)
        {
            if (segment == null)
            {
                throw new ArgumentNullException(nameof(segment));
            }
            if (segment.SegmentId == 0)
            {
                segment.SegmentId = _engine.NextSegmentId();
            }

            BattleUnit target = segment.Target;
            var result = new DamageResult
            {
                Target = target,
                Source = segment.Source,
                Type = segment.Type,
                Origin = segment.Origin,
                BaseAmount = segment.Amount,
                SegmentId = segment.SegmentId,
                AttackId = segment.AttackId,
                SegmentIndex = segment.SegmentIndex
            };
            if (target == null)
            {
                return result;
            }

            result.HpBefore = target.Hp;
            result.HpAfter = target.Hp;
            result.ShieldBefore = target.Shield;
            result.ShieldAfter = target.Shield;
            if (!target.IsAlive || segment.Amount <= 0 || _engine.IsBattleEnded)
            {
                return result;
            }

            if (segment.Origin == DamageOrigin.EnemyAttack && target.Kind == UnitKind.Player)
            {
                IReadOnlyList<IDamageInterceptionModule> modules = _engine.InterceptionModules;
                for (int i = 0; i < modules.Count; i++)
                {
                    if (modules[i].TryIntercept(new DamageInterceptionRequest(_engine, segment)))
                    {
                        result.Intercepted = true;
                        break;
                    }
                }
            }

            if (result.Intercepted)
            {
                _engine.Events.Record(BattleEventType.Damage,
                    "Segment " + segment.SegmentId + " (" + segment.Type + " " + segment.Amount + ") intercepted",
                    unitId: target.Id,
                    targetUnitId: segment.Source != null ? segment.Source.Id : 0,
                    cellId: target.CellId,
                    amount: segment.Amount,
                    value: 0,
                    tag: "intercepted");
                return result;
            }

            int shieldBefore = target.Shield;
            int hpBefore = target.Hp;
            int shieldDamage = 0;
            int bodyDamage = 0;

            if (shieldBefore > 0)
            {
                int shieldPool = Scale(segment.Amount, ShieldCoefficient(segment.Type));
                shieldDamage = Math.Min(shieldBefore, shieldPool);
                int overflow = shieldPool - shieldDamage;
                if (overflow > 0)
                {
                    bodyDamage = Scale(overflow, BodyCoefficient(segment.Type));
                }
            }
            else
            {
                bodyDamage = Scale(segment.Amount, BodyCoefficient(segment.Type));
            }

            target.Shield = shieldBefore - shieldDamage;
            if (bodyDamage > 0)
            {
                target.Hp = Math.Max(0, hpBefore - bodyDamage);
            }

            result.ShieldAfter = target.Shield;
            result.HpAfter = target.Hp;
            result.ShieldDamage = shieldDamage;
            result.BodyDamage = bodyDamage;

            _engine.Events.Record(BattleEventType.Damage,
                "Segment " + segment.SegmentId + ": " + segment.Type + " base " + segment.Amount +
                ", shield -" + shieldDamage + ", body -" + bodyDamage +
                (segment.Description == null ? string.Empty : " [" + segment.Description + "]"),
                unitId: target.Id,
                targetUnitId: segment.Source != null ? segment.Source.Id : 0,
                cellId: target.CellId,
                amount: segment.Amount,
                value: bodyDamage);

            if (target.Hp <= 0)
            {
                _engine.HandleUnitDied(target);
            }
            return result;
        }

        private double ShieldCoefficient(DamageType type)
        {
            return type == DamageType.Emp ? _engine.Rules.EmpVsShield : _engine.Rules.NormalVsShield;
        }

        private double BodyCoefficient(DamageType type)
        {
            return type == DamageType.Emp ? _engine.Rules.EmpVsBody : _engine.Rules.NormalVsBody;
        }

        private static int Scale(int amount, double coefficient)
        {
            if (amount <= 0 || coefficient <= 0)
            {
                return 0;
            }
            return (int)Math.Floor(amount * coefficient + 1e-9);
        }
    }
}
