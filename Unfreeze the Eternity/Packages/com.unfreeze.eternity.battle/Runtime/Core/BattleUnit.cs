using System;
using System.Collections.Generic;

namespace Unfreeze.Eternity.Battle
{
    public sealed class BattleUnit
    {
        private readonly List<StatusInstance> _statuses = new List<StatusInstance>();

        internal BattleUnit(
            int id,
            string name,
            Team team,
            UnitKind kind,
            int maxHp,
            int shield,
            int speed,
            int cellId,
            MovementTraits traits)
        {
            Id = id;
            Name = name ?? string.Empty;
            Team = team;
            Kind = kind;
            MaxHp = maxHp;
            Hp = maxHp;
            Shield = shield;
            Speed = speed;
            CellId = cellId;
            MovementTraits = traits;
        }

        public int Id { get; internal set; }

        public string Name { get; set; }

        public Team Team { get; }

        public UnitKind Kind { get; }

        public int MaxHp { get; }

        public int Hp { get; internal set; }

        public int Shield { get; set; }

        /// <summary>Used for enemy action order; higher speed acts first.</summary>
        public int Speed { get; set; }

        /// <summary>Current map cell id. Kept after death for area centering and logs.</summary>
        public int CellId { get; internal set; }

        public MovementTraits MovementTraits { get; set; }

        /// <summary>
        /// Remaining full rounds for a summoned temporary unit; -1 means it does not expire by
        /// duration (ordinary units and permanent summons). Summon effects set this value.
        /// </summary>
        public int RemainingRounds { get; internal set; } = -1;

        public bool IsAlive
        {
            get { return Hp > 0; }
        }

        public EnemyIntent CurrentIntent { get; internal set; }

        public IReadOnlyList<StatusInstance> Statuses
        {
            get { return _statuses; }
        }

        public bool HasStatus(string statusId)
        {
            for (int i = 0; i < _statuses.Count; i++)
            {
                if (string.Equals(_statuses[i].StatusId, statusId, StringComparison.Ordinal))
                {
                    return true;
                }
            }
            return false;
        }

        public int GetStatusStacks(string statusId)
        {
            int total = 0;
            for (int i = 0; i < _statuses.Count; i++)
            {
                if (string.Equals(_statuses[i].StatusId, statusId, StringComparison.Ordinal))
                {
                    total += _statuses[i].Stacks;
                }
            }
            return total;
        }

        public StatusInstance AddStatus(string statusId, int remainingRounds, int stacks, BattleUnit source)
        {
            if (string.IsNullOrWhiteSpace(statusId))
            {
                throw new ArgumentException("Status id must be non-empty.", nameof(statusId));
            }
            var status = new StatusInstance(statusId, remainingRounds, stacks, source);
            _statuses.Add(status);
            return status;
        }

        public bool RemoveStatus(StatusInstance status)
        {
            if (status == null)
            {
                return false;
            }
            return _statuses.Remove(status);
        }

        public override string ToString()
        {
            return Name + "#" + Id + " (" + Team + ", " + Hp + "/" + MaxHp +
                   ", shield " + Shield + ", cell #" + CellId + ")";
        }
    }

    /// <summary>
    /// A mark or buff. <see cref="RemainingRounds"/> is counted in full rounds (player turn +
    /// following enemy phase); negative values are permanent until removed explicitly.
    /// </summary>
    public sealed class StatusInstance
    {
        internal StatusInstance(string statusId, int remainingRounds, int stacks, BattleUnit source)
        {
            StatusId = statusId;
            RemainingRounds = remainingRounds;
            Stacks = stacks;
            Source = source;
        }

        public string StatusId { get; }

        public int RemainingRounds { get; internal set; }

        public int Stacks { get; internal set; }

        public BattleUnit Source { get; }

        public bool IsPermanent
        {
            get { return RemainingRounds < 0; }
        }
    }
}
