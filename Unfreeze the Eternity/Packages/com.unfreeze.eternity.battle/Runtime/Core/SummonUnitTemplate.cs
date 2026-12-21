using System;

namespace Unfreeze.Eternity.Battle
{
    /// <summary>
    /// Reusable data/behavior template for summoned units. Future decoy variants can derive from
    /// this class (or from <see cref="Decoy"/>) and override <see cref="OnSummoned"/>.
    /// </summary>
    public class SummonUnitTemplate
    {
        public SummonUnitTemplate(
            string name,
            UnitKind kind,
            Team team,
            int maxHp,
            int shield = 0,
            int speed = 0,
            bool taunt = false,
            int tauntRadius = 1,
            int durationRounds = -1,
            MovementTraits movementTraits = MovementTraits.None)
        {
            if (!Enum.IsDefined(typeof(UnitKind), kind))
            {
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown unit kind.");
            }
            if (kind == UnitKind.Player)
            {
                throw new ArgumentException("summon.unit cannot summon a player unit.", nameof(kind));
            }
            if (!Enum.IsDefined(typeof(Team), team))
            {
                throw new ArgumentOutOfRangeException(nameof(team), team, "Unknown team.");
            }
            if (kind == UnitKind.Enemy && team != Team.Enemy)
            {
                throw new ArgumentException("An enemy-kind summon must be on the Enemy team.", nameof(team));
            }
            if (maxHp <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxHp), maxHp, "maxHp must be positive.");
            }
            if (shield < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(shield), shield, "shield must be non-negative.");
            }
            if (speed < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(speed), speed, "speed must be non-negative.");
            }
            if (tauntRadius < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(tauntRadius), tauntRadius, "tauntRadius must be non-negative.");
            }
            if (taunt && tauntRadius == 0)
            {
                throw new ArgumentOutOfRangeException(nameof(tauntRadius), tauntRadius, "A taunting summon needs a positive radius.");
            }
            if (durationRounds == 0 || durationRounds < -1)
            {
                throw new ArgumentOutOfRangeException(nameof(durationRounds), durationRounds, "Use -1 for permanent or a positive number of rounds.");
            }
            if (name != null && string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("Summon template name must be non-empty.", nameof(name));
            }
            if ((movementTraits & ~MovementTraits.Ghost) != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(movementTraits), movementTraits, "Unknown movement traits.");
            }
            Name = string.IsNullOrWhiteSpace(name) ? kind.ToString() : name;
            Kind = kind;
            Team = team;
            MaxHp = maxHp;
            Shield = shield;
            Speed = speed;
            Taunt = taunt;
            TauntRadius = tauntRadius;
            DurationRounds = durationRounds;
            MovementTraits = movementTraits;
        }

        public string Name { get; }

        public UnitKind Kind { get; }

        public Team Team { get; }

        public int MaxHp { get; }

        public int Shield { get; }

        public int Speed { get; }

        public bool Taunt { get; }

        /// <summary>Stored as the stack count of the installed "taunt" status.</summary>
        public int TauntRadius { get; }

        /// <summary>Summon lifetime in full rounds, or -1 for permanent.</summary>
        public int DurationRounds { get; }

        public MovementTraits MovementTraits { get; }

        /// <summary>Hook for reusable summon behavior. Base templates do nothing.</summary>
        public virtual void OnSummoned(BattleEngine engine, BattleUnit unit)
        {
        }
    }

    /// <summary>
    /// Standard decoy: 1 HP, 0 shield/speed, taunt radius 2, lasting two rounds. Variants can
    /// derive from this class to change stats or override <see cref="SummonUnitTemplate.OnSummoned"/>.
    /// </summary>
    public class Decoy : SummonUnitTemplate
    {
        public const int DefaultMaxHp = 1;
        public const int DefaultTauntRadius = 2;
        public const int DefaultDurationRounds = 2;

        public Decoy(
            string name = "诱饵",
            int maxHp = DefaultMaxHp,
            int tauntRadius = DefaultTauntRadius,
            int durationRounds = DefaultDurationRounds,
            int shield = 0,
            int speed = 0,
            MovementTraits movementTraits = MovementTraits.None)
            : base(
                name,
                UnitKind.Decoy,
                Team.Player,
                maxHp,
                shield,
                speed,
                taunt: true,
                tauntRadius,
                durationRounds,
                movementTraits)
        {
        }
    }
}
