using System;
using System.Collections.Generic;
using Unfreeze.Eternity.Map;
using Unfreeze.Eternity.Map.Queries;

namespace Unfreeze.Eternity.Battle
{
    /// <summary>
    /// Dynamic unit occupancy layered over the authored <see cref="HexMap"/>. One unit per cell.
    /// The map asset itself never stores occupancy.
    /// </summary>
    public sealed class BattleBoard
    {
        private readonly HexMap _map;
        private readonly Dictionary<int, BattleUnit> _occupants = new Dictionary<int, BattleUnit>();

        internal BattleBoard(HexMap map)
        {
            _map = map ?? throw new ArgumentNullException(nameof(map));
        }

        public HexMap Map
        {
            get { return _map; }
        }

        public BattleUnit GetUnitAt(int cellId)
        {
            BattleUnit unit;
            return _occupants.TryGetValue(cellId, out unit) ? unit : null;
        }

        public bool IsOccupied(int cellId)
        {
            return _occupants.ContainsKey(cellId);
        }

        public bool IsOccupiedByOther(int cellId, BattleUnit unit)
        {
            BattleUnit occupant = GetUnitAt(cellId);
            return occupant != null && (unit == null || occupant.Id != unit.Id);
        }

        internal void Place(BattleUnit unit, int cellId)
        {
            if (unit == null)
            {
                throw new ArgumentNullException(nameof(unit));
            }
            HexCell cell = _map.GetCell(cellId);
            if (!cell.IsPlayable)
            {
                throw new BattleRuleException("Cell #" + cellId + " is not a playable battle cell.");
            }
            if (!cell.IsPassable)
            {
                throw new BattleRuleException("Cell #" + cellId + " is not passable.");
            }
            if (IsOccupiedByOther(cellId, unit))
            {
                throw new BattleRuleException("Cell #" + cellId + " is already occupied by unit #" + GetUnitAt(cellId).Id + ".");
            }

            if (unit.CellId != 0 && _occupants.TryGetValue(unit.CellId, out BattleUnit oldOccupant) && oldOccupant.Id == unit.Id)
            {
                _occupants.Remove(unit.CellId);
            }
            _occupants[cellId] = unit;
            unit.CellId = cellId;
        }

        internal void Move(BattleUnit unit, int cellId)
        {
            if (unit == null)
            {
                throw new ArgumentNullException(nameof(unit));
            }
            HexCell cell = _map.GetCell(cellId);
            if (!cell.IsPlayable)
            {
                throw new BattleRuleException("Cell #" + cellId + " is not a playable battle cell.");
            }
            if (IsOccupiedByOther(cellId, unit))
            {
                throw new BattleRuleException("Cell #" + cellId + " is already occupied by unit #" + GetUnitAt(cellId).Id + ".");
            }

            int previousCellId = unit.CellId;
            if (previousCellId == cellId)
            {
                return;
            }
            if (previousCellId != 0 && _occupants.TryGetValue(previousCellId, out BattleUnit previous) && previous.Id == unit.Id)
            {
                _occupants.Remove(previousCellId);
            }
            _occupants[cellId] = unit;
            unit.CellId = cellId;
        }

        internal void Remove(BattleUnit unit)
        {
            if (unit == null)
            {
                return;
            }
            if (_occupants.TryGetValue(unit.CellId, out BattleUnit occupant) && occupant.Id == unit.Id)
            {
                _occupants.Remove(unit.CellId);
            }
        }
    }

    /// <summary>
    /// Map traversal rules for a specific moving unit. Normal movement cannot enter an occupied
    /// cell; "幽灵" (Ghost) may pass through units but still cannot stop on them and cannot enter
    /// terrain obstacles.
    /// </summary>
    public sealed class BattleTraversalRules : ITraversalRules
    {
        private readonly BattleBoard _board;
        private readonly BattleUnit _mover;
        private readonly MovementTraits _traits;

        public BattleTraversalRules(BattleBoard board, BattleUnit mover, MovementTraits traits = MovementTraits.None)
        {
            _board = board ?? throw new ArgumentNullException(nameof(board));
            _mover = mover;
            _traits = mover != null ? mover.MovementTraits | traits : traits;
        }

        public bool CanEnterCell(HexMap map, HexCell cell)
        {
            if (cell == null || !cell.IsPlayable || !cell.IsPassable)
            {
                return false;
            }
            BattleUnit occupant = _board.GetUnitAt(cell.Id);
            if (occupant != null && (_mover == null || occupant.Id != _mover.Id))
            {
                return HasGhost;
            }
            return true;
        }

        public bool CanStopOnCell(HexMap map, HexCell cell)
        {
            if (cell == null || !cell.IsPlayable || !cell.IsPassable)
            {
                return false;
            }
            BattleUnit occupant = _board.GetUnitAt(cell.Id);
            return occupant == null || (_mover != null && occupant.Id == _mover.Id);
        }

        public int GetEnterCost(HexMap map, HexCell cell)
        {
            return Math.Max(0, cell.MoveCost);
        }

        public bool CanUseLink(HexMap map, MapLink link, int fromCellId)
        {
            return true;
        }

        public int GetLinkCost(HexMap map, MapLink link, int fromCellId)
        {
            return Math.Max(0, link.Cost);
        }

        private bool HasGhost
        {
            get { return (_traits & MovementTraits.Ghost) != 0; }
        }
    }
}
